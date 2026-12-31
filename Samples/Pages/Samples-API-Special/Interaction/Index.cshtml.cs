/* Interaction sample - demonstrates the interaction kit of the browser viewer, with TatukGIS Developer Kernel for
   ASP.NET Core.

   What the sample shows:
     - the cities of the map as a layer of the browser: a click on a city shows a popup with its name and position,
       which follows the map when it is moved or zoomed
     - the name of the city under the mouse, found with a tolerance in pixels
     - the coordinates under the mouse in map units, degrees or degrees, minutes and seconds
     - keys move and zoom the map: a click on the map gives it the focus, then the arrows and + and -
     - the mode chosen on the page stays when the zoom buttons ask the server for a new map

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.ShowPopup, TGIS_Popup: a popup at a map point (JavaScript)
     - TGIS_ViewerWeb.LocateAll with a TPoint: shapes near a point on the viewer, closest first (JavaScript)
     - TGIS_CoordinateReadout, TGIS_Utils.FormatLatitude, FormatLongitude (JavaScript)
     - TGIS_ViewerWeb.EnableKeyboard, AddEventListener('click'), KeepMode (JavaScript)
     - TGIS_Layer.Project: a point of a layer in the coordinate system of the viewer (server)
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.Interaction
{
    /// <summary>
    /// Interaction page: a map of Poland with its cities as a layer of the browser.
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
        /// Prepares the viewer: the map is opened on Load.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Page handler: the named cities of the map, with their points in the coordinate system of the viewer.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <returns>a list of { name, x, y }, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetCities(string gis_id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: read its layer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                var cities = new List<object>();
                if (v.Get("city1") is TGIS_LayerVector lv)
                {
                    foreach (TGIS_Shape shp in lv.Loop())
                    {
                        string name = Convert.ToString(shp.GetField("PPPTNAME"))?.Trim();
                        if (string.IsNullOrEmpty(name) || shp.IsEmpty)
                            continue;
                        TGIS_Point ptg = lv.Project(shp.GetPoint(0, 0)); // the layer may have another system
                        cities.Add(new { name, x = ptg.X, y = ptg.Y });
                    }
                }
                return cities;
            }, HttpContext));
        }

        /// <summary>
        /// Opens the map of Poland.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\DCW\poland.ttkgp"));
        }
    }
}
