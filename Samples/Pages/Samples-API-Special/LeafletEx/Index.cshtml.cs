/* LeafletEx sample - demonstrates a TatukGIS map drawn in a canvas layer of a Leaflet map built by the page,
   with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - a Leaflet map made by the page script: Mapbox tiles when a Mapbox access token is configured,
       OpenStreetMap tiles without it
     - the TatukGIS viewer (rendering-mode="Html5") follows the view of the Leaflet map; its image is drawn
       into a Leaflet canvas layer (L.CanvasLayer.js)
     - the TatukGIS map of Poland with a transparent background and a half transparent country area, in Web
       Mercator (EPSG:3785, the old code of 3857)
     - the token is read from the configuration, never written in the page source

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.Color, TGIS_Layer.Transparency: a transparent map over the tiles
     - TGIS_ViewerWeb.SetCSByEPSG: the coordinate system of the map, the same as of the tiles
     - GIS.Renderer.getCanvas in the browser: the image of the map for the canvas layer
*/

using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Configuration;
using System;
using System.Drawing;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.LeafletEx
{
    /// <summary>
    /// LeafletEx page: a map of Poland in a canvas layer of a Leaflet map.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;
        /// <summary>
        /// The configuration of the application, for the Mapbox token.
        /// </summary>
        private readonly IConfiguration _configuration;

        /// <summary>
        /// The map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;

        /// <summary>
        /// Mapbox access token for the background map, from the configuration (Mapbox:AccessToken in appsettings.json,
        /// user secrets or the Mapbox__AccessToken environment variable). Without it the page shows OpenStreetMap.
        /// </summary>
        public string MapboxToken { get; private set; }

        /// <summary>
        /// Creates the page model with the DK service and the configuration.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        /// <param name="configuration">configuration of the application</param>
        public IndexModel(IGIS_Service gisService, IConfiguration configuration)
        {
            _gisService = gisService;
            _configuration = configuration;
        }

        /// <summary>
        /// Prepares the viewer, reads the Mapbox token and gives the page the Leaflet style sheet with its hash.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            MapboxToken = _configuration["Mapbox:AccessToken"];
            ViewData["LeafletCSS"] = "https://unpkg.com/leaflet@1.9.4/dist/leaflet.css";
            ViewData["LeafletCSSIntegrity"] = "sha256-p4NxAoJBhIIN+hmNHrzRCf9tD/miZyoHS5obTRR9BMY="; // SRI: the browser refuses a changed file
        }

        /// <summary>
        /// Opens the project with a transparent background and a half transparent country area in Web Mercator.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.RestrictedDrag = false;
            GIS.Color = TGIS_Color.FromARGB((uint)Color.Transparent.ToArgb());
            GIS.Lock();
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\DCW\poland.ttkgp"));
            GIS.Get("Country area").Transparency = 50;
            GIS.SetCSByEPSG(3785);
            GIS.Unlock();
        }



    }
}
