using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.IO;

namespace Samples
{
    /// <summary>
    /// Entry point of the samples application.
    /// </summary>
    public class Program
    {
        /// <summary>
        /// Builds the web host, prepares the sample data and runs the host.
        /// </summary>
        /// <param name="args">command line arguments</param>
        public static void Main(string[] args)
        {
            IHost host = CreateHostBuilder(args).Build();
            // TatukGIS: the sample data is downloaded at the first start and copied to App_Data
            SampleData.Init(host.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath,
                host.Services.GetRequiredService<ILogger<Program>>());
            host.Run();
        }

        /// <summary>
        /// Creates the host: the content root is the current folder (App_Data is found there), IIS integration, Startup.
        /// </summary>
        /// <param name="args">command line arguments</param>
        /// <returns>the host builder</returns>
        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseContentRoot(Directory.GetCurrentDirectory());
                    webBuilder.UseIISIntegration();
                    webBuilder.UseStartup<Startup>();
                });
    }
}
