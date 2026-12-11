
using System;
using Microsoft.Extensions.Configuration;

namespace BITS
{
    public class ConfigDB
    {
        public static string GetMySqlConnectionString()
        {
            string folder = AppContext.BaseDirectory;

            var builder = new ConfigurationBuilder()
                .SetBasePath(folder)
                .AddJsonFile("mySqlSettings.json",
                    optional: false,
                    reloadOnChange: true);

            string connectionString = builder.Build()
                .GetConnectionString("mySql")
                ?? throw new InvalidOperationException(
                    "MySQL connection string not found.");

            return connectionString;
        }
    }
}
