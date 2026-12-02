using System;

namespace EFCore.BulkExtensions;

/// <summary>
/// Values that <see cref="IQueryableBatchExtensions.InsertFromQuery{TSource, TTarget}"/> writes into its SQL itself. They can only be the value
/// a selector assigns to a property, and cannot run anywhere else.
/// </summary>
public static class InsertFromQueryFunctions
{
    /// <summary>
    /// A new id for every inserted row and every property assigned it: the insert writes <c>NEWID()</c> for each such property, so three
    /// properties assigned <c>NewId()</c> get three different values on every row.
    /// </summary>
    /// <remarks>
    /// <c>Guid.NewGuid()</c> gives a new value on every row too, but EF Core projects it once, so all the properties assigned it share
    /// that row's value. A property with a value converter cannot be assigned <c>NewId()</c>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Always, when it runs: it is only a marker in an InsertFromQuery selector.</exception>
    public static Guid NewId() =>
        throw new InvalidOperationException(
            $"{nameof(InsertFromQueryFunctions)}.{nameof(NewId)}() can only be assigned to a property in a selector of InsertFromQuery, which writes it as NEWID().");
}
