namespace EFCore.BulkExtensions;

/// <summary>
/// Options for <see cref="IQueryableBatchExtensions.InsertFromQuery{TSource, TTarget}(System.Linq.IQueryable{TSource}, System.Linq.Expressions.Expression{System.Func{TSource, TTarget}}, InsertFromQueryOptions)"/>.
/// </summary>
public sealed class InsertFromQueryOptions
{
    /// <summary>
    /// Ends the <c>INSERT</c> with <c>OPTION (RECOMPILE)</c>, so SQL Server plans it for this call's parameter values and row counts
    /// instead of reusing the plan it cached for an earlier call, at the cost of compiling it every time.
    /// </summary>
    public bool Recompile { get; init; }
}
