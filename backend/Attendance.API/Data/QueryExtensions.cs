using System.Linq.Expressions;
using Attendance.API.DTOs.Common;
using Attendance.API.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Data;

public static class QueryExtensions
{
    /// <summary>ILIKE pattern matching <paramref name="term"/> literally anywhere in the text.</summary>
    public static string ContainsPattern(string term) =>
        "%" + term.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    /// <summary>
    /// Sorts by a property of the projected row. <paramref name="allowed"/> maps the public sort key to the property name.
    /// Empty values go last in both directions, and Id breaks ties so paging is stable.
    /// </summary>
    public static IQueryable<T> SortBy<T>(this IQueryable<T> source, PagedQuery query,
        IReadOnlyDictionary<string, string> allowed, string defaultKey, bool defaultDescending = false, string idProperty = "Id")
    {
        var key = string.IsNullOrWhiteSpace(query.SortBy) ? defaultKey : query.SortBy;
        if (!allowed.TryGetValue(key, out var property))
            throw AppException.Validation("sortBy", $"Không hỗ trợ sắp xếp theo '{key}'. Giá trị hợp lệ: {string.Join(", ", allowed.Keys)}.");

        var descending = query.SortDirection is null
            ? string.IsNullOrWhiteSpace(query.SortBy) && defaultDescending
            : query.SortDirection.Equals("desc", StringComparison.OrdinalIgnoreCase);

        var row = Expression.Parameter(typeof(T), "row");
        var body = Expression.Property(row, property);
        var expression = source.Expression;
        var method = nameof(Queryable.OrderBy);

        void Append(Expression selector, bool desc)
        {
            var name = method + (desc ? "Descending" : "");
            expression = Expression.Call(typeof(Queryable), name, [typeof(T), selector.Type], expression,
                Expression.Quote(Expression.Lambda(selector, row)));
            method = nameof(Queryable.ThenBy);
        }

        if (!body.Type.IsValueType || Nullable.GetUnderlyingType(body.Type) is not null)
            Append(Expression.Equal(body, Expression.Constant(null, body.Type)), false);
        Append(body, descending);
        if (property != idProperty) Append(Expression.Property(row, idProperty), descending);

        return source.Provider.CreateQuery<T>(expression);
    }

    public static async Task<PagedResult<TResult>> ToPagedAsync<T, TResult>(this IQueryable<T> source, PagedQuery query,
        Func<T, TResult> map, CancellationToken ct)
    {
        var total = await source.CountAsync(ct);
        var rows = await source.Skip((query.PageNumber - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        return new PagedResult<TResult>(rows.Select(map).ToList(), query.PageNumber, query.PageSize, total);
    }
}
