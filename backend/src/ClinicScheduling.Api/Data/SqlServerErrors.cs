using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduling.Api.Data;

public static class SqlServerErrors
{
    // 2601: Cannot insert duplicate key row in object with unique index.
    // 2627: Violation of UNIQUE KEY / PRIMARY KEY constraint.
    private static readonly int[] UniqueViolationNumbers = [2601, 2627];

    public static bool IsUniqueViolation(this DbUpdateException ex, string? indexName = null)
    {
        if (ex.InnerException is not SqlException sql || !UniqueViolationNumbers.Contains(sql.Number))
            return false;

        return indexName is null || sql.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
    }
}
