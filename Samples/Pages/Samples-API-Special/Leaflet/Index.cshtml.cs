/* Leaflet sample - demonstrates a TatukGIS map drawn over a Leaflet map of OpenStreetMap, with TatukGIS
   Developer Kernel for ASP.NET Core.

   What the sample shows:
     - rendering-mode="Leaflet": a Leaflet map with OpenStreetMap tiles of the TatukGIS tile server under the
       map of the TatukGIS viewer
     - the TatukGIS map of Poland with a transparent background and a half transparent country area, in Web
       Mercator (EPSG:3785, the old code of 3857)
     - moving and zooming the Leaflet map moves the TatukGIS map with it
     - the Leaflet style sheet loaded with a Subresource Integrity hash

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.Color: a transparent background, so the map below is seen
     - TGIS_Layer.Transparency: the opacity of a layer (0 invisible, 100 opaque)
     - TGIS_ViewerWeb.SetCSByEPSG: the coordinate system of the map, the same as of the tiles
     - TGIS_ViewerWeb.RestrictedDrag: off, so the map can be moved past its extent like the Leaflet map
*/

using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Drawing;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.Leaflet
{
    /// <summary>
    /// Leaflet page: a map of Poland over a Leaflet map of OpenStreetMap.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// Prepares the viewer and gives the page the Leaflet style sheet with its hash.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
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
