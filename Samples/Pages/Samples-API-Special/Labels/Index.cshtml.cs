/* Labels sample - demonstrates labels and line styles of the layers of the browser, with TatukGIS Developer Kernel
   for ASP.NET Core.

   What the sample shows:
     - the names of the cities placed at the first free one of several positions, so that they do not cover each
       other, and optionally not the markers of other cities
     - a route through cities with a dot at its start, an arrow at its end and arrows along it
     - a label of several lines in a frame, turned around its point
     - the city under the mouse drawn bigger, with its name, as a temporary shape that is not in a layer

   Key TatukGIS API concepts shown here:
     - TGIS_ParamsVectorLabel.Positions, Allocator; TGIS_LabelsAlocator.AvoidMarkers (JavaScript)
     - TGIS_ParamsVectorLine.StartMarker, EndMarker, ArrowSpacing, LineCap, LineJoin (JavaScript)
     - TGIS_ParamsVectorLabel.Alignment, OutlineStrokeStyle, Angle; TGIS_Renderer.MeasureLabel (JavaScript)
     - TGIS_Renderer.DrawShapeEx in TGIS_ViewerWeb.OnAfterDraw, TGIS_GeometryFactory.CreateShape (JavaScript)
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

namespace Samples.Pages.Samples_API_Special.Labels
{
    /// <summary>
    /// Labels page: a map of Poland with its cities and a route as layers of the browser.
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
        /// Opens the map of Poland without its cities: the browser draws them, with their names.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\DCW\poland.ttkgp"));
            if (GIS.Get("city1") is TGIS_LayerVector lv)
                lv.Active = false; // its shapes are still read by OnGetCities
        }
    }
}
