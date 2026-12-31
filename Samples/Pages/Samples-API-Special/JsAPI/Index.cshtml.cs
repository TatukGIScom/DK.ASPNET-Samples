/* JsAPI sample - demonstrates the JavaScript API of the map in the browser, with TatukGIS Developer Kernel
   for ASP.NET Core.

   What the sample shows:
     - map commands sent from page scripts: zoom in, zoom out, full extent, zoom to a level
     - REST functions called from the page: length and area in a coordinate system, projecting points, and a
       property of the viewer
     - a layer built in the browser (points with a picture symbol) and drawn over the map of the server
     - the snapping layer set by a page handler, so new points snap to the polygons
     - a long page handler (2 seconds): two calls sent together finish one after the other, because the server
       works with a viewer one request at a time
     - the viewer lifetime: heartbeat, a manual heartbeat that tells whether the server still has the viewer,
       and release-on-leave (the viewer is released when the page is left)

   Key TatukGIS API concepts shown here:
     - GIS.SendGisCommand, GIS.SendToHandler, GIS.CallRestFunction: commands, page handlers and REST functions
     - TGIS_LayerVector, TGIS_ShapeMultiPoint in the browser: client layers drawn by the client renderer
     - GIS.StartHeartbeat, StopHeartbeat, SendHeartbeat: keep the viewer of an idle page alive
     - TGIS_ViewerWeb.SetSnapLayer: the layer and the extent new points snap to
     - TGIS_LayerVector.LocateEx: the shape near a point, with the distance and the part
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.JsAPI
{
    /// <summary>
    /// JsAPI page: a map of Poland driven by page scripts through the JavaScript API.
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
        /// Prepares the viewer: the project is opened on Load; in Select or Auto mode a click selects or unselects a polygon.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;

            GIS.Click += (s, e) =>
            {
                TGIS_Shape shp;
                TGIS_LayerVector ll;
                TGIS_Point point, ptg = new TGIS_Point();
                double prec = 0;

                point = GIS.ScreenToMap(new System.Drawing.Point(e.X, e.Y));
                prec = 100 / GIS.Zoom;
                double dist = 0;
                int part = 0;
                ll = (TGIS_LayerVector)GIS.Items[0];
                shp = (TGIS_Shape)ll.LocateEx(point, prec, -1, ref dist, ref part, ref ptg, true);

                if (shp != null)
                {
                    if ((GIS.Mode == TatukGIS.NDK.ASPNET.Components.TGIS_ViewerMode.Select) || (GIS.Mode == TatukGIS.NDK.ASPNET.Components.TGIS_ViewerMode.Auto))
                    {
                        shp.IsSelected = !shp.IsSelected;
                    }
                }
            };
        }

        /// <summary>
        /// Opens the project with the polygons.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\polygons.ttkproject"));
        }

        /// <summary>
        /// Page handler: sets the polygon layer as the snapping layer for the visible area.
        /// </summary>
        /// <param name="id">id of the viewer of the page</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetSetSnapLayer(string id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                if ((!v.IsEmpty) && (v.Items[0] is TGIS_LayerVector ll))
                {
                    var ext = v.CS.ExtentToCS(ll.CS, v.VisibleExtent);
                    v.SetSnapLayer(ll, ext);
                }

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Page handler SendCommand: a long operation on the viewer (2 seconds). The server works with a viewer one
        /// request at a time, so two calls sent together finish one after the other.
        /// </summary>
        /// <param name="gis_id">id of the viewer</param>
        /// <returns>the map update, or 404 when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetSendCommand(string gis_id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                Thread.Sleep(2000); // the long operation: it holds the viewer, other requests of this map wait

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }
    }
}
