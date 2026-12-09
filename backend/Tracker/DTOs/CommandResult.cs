using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record CommandResult(
    Outcome Outcome,
    Guid? Id = null
    );