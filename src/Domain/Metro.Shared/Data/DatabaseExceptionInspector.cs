namespace Metro.Shared.Data
{
    public static class DatabaseExceptionInspector
    {
        public const string PostgreSqlUniqueViolationCode = "23505";

        public static bool IsUniqueViolation(Exception exception, string? constraintNameContains = null)
        {
            for (var current = exception; current is not null; current = current.InnerException)
            {
                var sqlState = GetStringProperty(current, "SqlState");
                if (!string.Equals(sqlState, PostgreSqlUniqueViolationCode, StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(constraintNameContains))
                {
                    return true;
                }

                var constraintName = GetStringProperty(current, "ConstraintName");
                if (!string.IsNullOrEmpty(constraintName)
                    && constraintName.Contains(constraintNameContains, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string? GetStringProperty(Exception exception, string propertyName)
        {
            var property = exception.GetType().GetProperty(propertyName);
            return property?.GetValue(exception) as string;
        }
    }
}
