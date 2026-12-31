using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Data.Common;
using TatukGIS.NDK.ASPNET.Extensions;

namespace Samples
{
    /// <summary>
    /// Startup of the samples application: the services and the request pipeline, with the TatukGIS parts marked
    /// "TatukGIS".
    /// </summary>
    public class Startup
    {
        /// <summary>
        /// Creates the startup with the configuration of the application.
        /// </summary>
        /// <param name="configuration">configuration of the application</param>
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        /// <summary>
        /// The configuration of the application.
        /// </summary>
        public IConfiguration Configuration { get; }

        /// <summary>
        /// Adds the services: the session (the viewers belong to it), the DK service with the same idle time, the
        /// viewer handler of the Markup sample, controllers (the DK API), Razor Pages, and the ADO.NET provider of
        /// SQLite used by the *_adonet layers on Linux.
        /// </summary>
        /// <param name="services">the services of the application</param>
        public void ConfigureServices(IServiceCollection services)
        {
            services.Configure<CookiePolicyOptions>(options =>
            {
                // This lambda determines whether user consent for non-essential cookies is needed for a given request.
                options.CheckConsentNeeded = context => false;
                options.MinimumSameSitePolicy = SameSiteMode.None;
            });

            // TatukGIS
            var timeout = 5;
            services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
            services.AddDistributedMemoryCache();
            services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(timeout);
                options.Cookie.IsEssential = true;
            }
            );
            // TatukGIS
            services.AddGISService(o =>
            {
                o.IdleTimeout = TimeSpan.FromSeconds(timeout * 60 + 60); // the session time and a minute
                o.UploadMaxBytes = 10 * 1024 * 1024; // files shown by the Sketch sample (api rest/convert/togeojson)
            });
            services.AddGisViewerHandler<MarkupSampleHandler>("markup"); // server code of the Samples-Basic/Markup map
            services.AddGisViewerHandler<ClassificationSampleHandler>("classification"); // Samples-API-General/Classification
            services.AddGisViewerHandler<LeafletHybridSampleHandler>("leaflet-hybrid"); // Samples-API-Special/LeafletHybrid
            services.AddGisViewerHandler<OgcFeaturesSampleHandler>("ogc-features"); // Samples-API-Special/OgcFeatures
            services.AddGisViewerHandler<ProjectionsSampleHandler>("projections"); // Samples-API-General/Projections
            services.AddGisViewerHandler<UploadsSampleHandler>("uploads"); // Samples-API-Special/Uploads
            services.AddHealthChecks().AddGisHealthCheck(); // /health: the viewers kept by the service
            // tiles of the Poland project for Leaflet, OpenLayers and MapLibre (Samples-API-Special/WebTiles)
            services.AddGisTiles(o => o.AddMap("poland", System.IO.Path.Combine("App_Data", "Poland", "DCW", "poland.ttkproject"), m =>
            {
                m.PoolSize = 8;
                m.Attribution = "Poland: TatukGIS sample data";
            }));
            // WMS 1.3.0 and 1.1.1 of the Poland project (Samples-API-Special/Wms)
            services.AddGisWms(o => o.AddMap("poland", System.IO.Path.Combine("App_Data", "Poland", "DCW", "poland.ttkproject"), m =>
            {
                m.Title = "Poland - TatukGIS sample WMS";
                m.Abstract = "The Poland project of the samples, published by TatukGIS Developer Kernel for ASP.NET Core.";
                m.CRS.Add("EPSG:2180"); // the Polish national grid, besides EPSG:4326 and EPSG:3857
            }));
            // maps of the custom element tatukgis-viewer: the MVC view Samples-Hosting/Elements and the plain HTML
            // page /Elements/Poland.html name them (map="poland"); a page never names a file
            services.AddGisElements(o =>
            {
                o.AddMap("poland", System.IO.Path.Combine("App_Data", "Poland", "DCW", "poland.ttkproject"));
                o.AddMap("poland-water", System.IO.Path.Combine("App_Data", "Poland", "DCW", "poland.ttkproject"), m =>
                    m.Load = v =>
                    {
                        // Load prepares each viewer of the map: the same project with the cities and roads off
                        foreach (string name in new[] { "city", "city1", "rdline" })
                            if (v.Get(name) is TatukGIS.NDK.TGIS_Layer la)
                                la.Active = false;
                    });
            });
            // TatukGIS
            services.AddControllersWithViews(); // the controllers of the library and the MVC sample (Views)

            services.AddRazorPages();

            DbProviderFactories.RegisterFactory("Microsoft.Data.Sqlite", Microsoft.Data.Sqlite.SqliteFactory.Instance);
        }

        /// <summary>
        /// Builds the request pipeline: errors, HTTPS, static files, cookies, session, routing, the DK helper and the
        /// endpoints of the pages and of the DK API controllers.
        /// </summary>
        /// <param name="app">the application</param>
        /// <param name="env">the hosting environment</param>
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseCookiePolicy();
            // TatukGIS
            app.UseSession();

            app.UseRouting();
            app.UseAuthorization();

            // TatukGIS
            app.UseGISHelper();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapRazorPages();
                // TatukGIS
                endpoints.MapControllers();
                endpoints.MapHealthChecks("/health");
                endpoints.MapGisTiles(); // /tatukgis/tiles/poland/{z}/{x}/{y}.png and the TileJSON /tatukgis/tiles/poland
                endpoints.MapGisWms();   // /tatukgis/wms/poland?SERVICE=WMS&REQUEST=GetCapabilities
            });
        }
    }
}
