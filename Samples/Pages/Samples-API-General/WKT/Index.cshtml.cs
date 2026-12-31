/* WKT sample - demonstrates creating shapes from Well-Known Text, with TatukGIS Developer Kernel for
   ASP.NET Core.

   What the sample shows:
     - a list of geometry types: POINT, MULTIPOINT, LINESTRING, MULTILINESTRING, POLYGON (with a hole)
     - the shape of the chosen type is created from a WKT text and put into an in-memory layer
     - the map zooms to the new shape

   Key TatukGIS API concepts shown here:
     - TGIS_Utils.GisCreateShapeFromWKT: a shape from a WKT text
     - TGIS_LayerVector: an in-memory layer (RevertShapes, AddShape)
     - TGIS_ViewerWeb.FullExtent: shows the whole content of the map
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.WKT
{
    /// <summary>
    /// WKT page: shapes created from WKT texts of five geometry types.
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
        /// Prepares the viewer: the layer and the first shape are made on Load.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Adds the in-memory layer and shows the polygon.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            TGIS_LayerVector layerObj = new TGIS_LayerVector();
            layerObj.Name = "output";
            layerObj.Params.Area.Color = TGIS_Color.FromRGB(255, 0, 0);
            GIS.Add(layerObj);
            GIS.RestrictedDrag = false;

            BuildWKT(GIS, "5");
            GIS.FullExtent();
        }

        /// <summary>
        /// Page handler called by the list: shows the shape of the chosen type.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="wkt">the type: 1 POINT, 2 MULTIPOINT, 3 LINESTRING, 4 MULTILINESTRING, 5 POLYGON</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetWKT(string gis_id, string wkt)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                BuildWKT(v, wkt);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Replaces the shape in the layer with a shape of a type, made from its WKT text.
        /// </summary>
        /// <param name="gis">the viewer</param>
        /// <param name="value">the type, 1-5 (see OnGetWKT); another value leaves the layer empty</param>
        private static void BuildWKT(TGIS_ViewerWeb gis, string value)
        {
            TGIS_LayerVector layerObj = (TGIS_LayerVector)gis.Get("output");
            layerObj.RevertShapes();

            // change text with WKT string if new object type is set
            var wkt = "";
            switch (value)
            {
                case "1":
                    wkt = "POINT (30 30)"; break;
                case "2":
                    wkt = "MULTIPOINT (4 4, 5 5, 6 6 ,7 7)"; break;
                case "3":
                    wkt = "LINESTRING (3 3, 10 10)"; break;
                case "4":
                    wkt = "MULTILINESTRING ((1 1, 3 3, 4 4, 6 6),(2 4, 5 7, 8 10, 11 13))"; break;
                case "5":
                    wkt = "POLYGON( ( 5 5, 25 5, 25 25, 5 25, 5 5), ( 10 10, 10 20, 20 20, 20 10, 10 10))"; break;
            }

            // build the shape from the WKT text
            TGIS_Shape shp = TGIS_Utils.GisCreateShapeFromWKT(wkt);

            if (shp != null)
            {
                layerObj.AddShape(shp);
            }

            gis.FullExtent();
        }
    }
}
