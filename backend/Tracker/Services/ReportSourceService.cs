using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services.Accounts;

namespace Tracker.Services;

public sealed class ReportSourceService(
    TrackerDbContext db,
    SessionService sessionService)
{
    private enum Operation
    {
        Create,
        Reset,
        Revoke
    }
    
    public async Task<List<ReportSourceResponse>?> GetSourcesAsync(
        Guid projectId,
        CancellationToken ct = default) =>
        await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived)
            .Select(p => p.ReportSources
                .OrderBy(s => s.Name).ThenBy(s => s.Id)
                .Select(s => new ReportSourceResponse(s.Id, s.Name)).ToList())
            .SingleOrDefaultAsync(ct);
    
    public async Task<ChangeReportSourceResult> CreateAsync(
        Guid projectId,
        ClaimsPrincipal principal,
        CreateReportSourceRequest request,
        CancellationToken ct = default) =>
        await ChangeAsync(projectId, null, principal, Operation.Create, request.Name, ct);

    public async Task<ChangeReportSourceResult> ResetAsync(
        Guid projectId,
        Guid sourceId,
        ClaimsPrincipal principal,
        CancellationToken ct = default) =>
        await ChangeAsync(projectId, sourceId, principal, Operation.Reset, null, ct);

    public async Task<ChangeReportSourceResult> RevokeAsync(
        Guid projectId,
        Guid sourceId,
        ClaimsPrincipal principal,
        CancellationToken ct = default) =>
        await ChangeAsync(projectId, sourceId, principal, Operation.Revoke, null, ct);
    
    
    
    private async Task<ChangeReportSourceResult> ChangeAsync(
        Guid projectId,
        Guid? sourceId,
        ClaimsPrincipal principal,
        Operation operation,
        string? name,
        CancellationToken ct)
    {
        var profileKind = principal.FindFirstValue("profile_kind");

        if (principal.Identity?.IsAuthenticated != true || profileKind is not ("user" or "admin") ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) 
            return new ChangeReportSourceResult(ChangeReportSourceStatus.Unauthorized);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Shared(db, $"account:{profileKind}:{userId}", ct);

        var profile = await sessionService.GetCurrentProfileAsync(principal, ct);

        if (profile is null)
            return new ChangeReportSourceResult(ChangeReportSourceStatus.Unauthorized);

        if (!profile.IsAdmin)
            return new ChangeReportSourceResult(ChangeReportSourceStatus.Forbidden);

        
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var projectExists = await db.Projects.AnyAsync(p => p.Id == projectId && !p.IsArchived, ct);

        if (!projectExists)
            return new ChangeReportSourceResult(ChangeReportSourceStatus.NotFound);

        
        ReportSource source;

        if (operation == Operation.Create)
        {
            source = new ReportSource
            {
                ProjectId = projectId,
                Name = name!.Trim()
            };

            db.ReportSources.Add(source);
        }
        else
        {
            var existing =
                await db.ReportSources.SingleOrDefaultAsync(s => s.ProjectId == projectId && s.Id == sourceId, ct);

            if (existing is null)
                return new ChangeReportSourceResult(ChangeReportSourceStatus.NotFound);

            source = existing;
        }

        
        string? key = null;

        if (operation == Operation.Revoke)
        {
            source.KeyHash = null;
        }
        else
        {
            key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            source.KeyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: "report_sources_project_id_normalized_name_key"
                                           })
        {
            return new ChangeReportSourceResult(ChangeReportSourceStatus.AlreadyExists);
        }

        
        await transaction.CommitAsync(ct);

        return new ChangeReportSourceResult(ChangeReportSourceStatus.Changed, source.Id, source.Name, key);
    }

    
    
    public async Task<ReceiveExternalReportResult> ReceiveAsync(
        Guid projectId,
        string key,
        ReceiveExternalReportRequest request,
        CancellationToken ct = default)
    {
        var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);

        
        var sourceId = await db.ReportSources
            .Where(s => s.ProjectId == projectId && !s.Project.IsArchived && s.KeyHash == keyHash)
            .Select(s => (Guid?)s.Id).SingleOrDefaultAsync(ct);

        if (sourceId is null)
            return new ReceiveExternalReportResult(ReceiveExternalReportStatus.Unauthorized);

        var externalId = request.ExternalId!.Trim();
        var content = request.Content!.Trim();

        
        await TransactionAdvisoryLocks.Exclusive(db, $"external:{sourceId.Value}:{externalId}", ct);

        var existing =
            await db.Reports.SingleOrDefaultAsync(
                r => r.ExternalSourceId == sourceId.Value && r.ExternalId == externalId, ct);

        if (existing is not null)
            return existing.Content != content
                ? new ReceiveExternalReportResult(ReceiveExternalReportStatus.Conflict)
                : new ReceiveExternalReportResult(ReceiveExternalReportStatus.Received, existing.Id);

        
        var report = new Report
        {
            ProjectId = projectId,
            ExternalSourceId = sourceId.Value,
            ExternalId = externalId,
            Content = content,
            State = ReportState.NotProcessed
        };

        db.Reports.Add(report);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: "reports_external_source_id_external_id_idx"
                                           })
        {
            return new ReceiveExternalReportResult(ReceiveExternalReportStatus.Conflict);
        }

        await transaction.CommitAsync(ct);

        return new ReceiveExternalReportResult(ReceiveExternalReportStatus.Received, report.Id);
    }
}