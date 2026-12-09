using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record QueryResult<T>(
    Outcome Outcome,
    T? Value = null
    ) where T : class;