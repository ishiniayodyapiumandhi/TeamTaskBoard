using Microsoft.Extensions.Configuration;
using TeamTaskBoard.Api.Data;

internal static class DevConnectionCheck
{
    public static async Task<int> Run()
    {
        using var settings = new ConfigurationManager();
        settings.AddEnvironmentVariables();
        try
        {
            await SchemaPrerequisites.Verify(settings);
            Console.WriteLine("PASS: TeamFlow database connection and schema preflight.");
            return 0;
        }
        catch (InvalidOperationException error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}
