/* LocateCounty sample - demonstrates finding the county under a click on a map that fills the browser window,
   with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - a click on the map finds the county under the mouse, zooms to it and marks it
     - the name, region and population of the county are shown on the page
     - the map follows the size of the browser window: the page sends the new size, the server draws again
     - a scale bar that follows the map

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.Click, Locate, FitScope: find the shape under a click and zoom to it
     - TGIS_ViewerWeb.Field, SetParameters: read attributes of the shape and send them to the page
     - TGIS_ViewerWeb.Width, Height: the size of the map image, changed by a page handler
     - IGIS_Service.UseViewerAsync: one request at a time with the viewer of the user
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_Basic.LocateCounty
{
    /// <summary>
    /// LocateCounty page: a map of Wisconsin in the whole window that shows the county under a click.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The uid of the found county, 0 when none.
        /// </summary>
        private long uid;

        /// <summary>
        /// The map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;
        /// <summary>
        /// The scale bar of the map.
        /// </summary>
        public TGIS_ScaleWeb GIS_Scale;

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// Prepares the viewer and the scale bar.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            GIS.Click += GIS_Click;

            // called during drawing context
            GIS.PaintExtra += GIS_PaintExtra;
            uid = 0;

            GIS_Scale = _gisService.ScaleControl("GIS_Scale");
            GIS_Scale.Load += GISScale_Load;
        }

        /// <summary>
        /// Marks the found county on the map with the FlushS style of the project.
        /// </summary>
        /// <param name="_sender">the drawing context</param>
        /// <param name="_e">renderer of the map</param>
        private void GIS_PaintExtra(object _sender, TGIS_RendererEventArgs _e)
        {
            if (uid > 0)
                GIS.DrawScope("counties", $"GIS_UID = {uid}", "FlushS");
        }

        /// <summary>
        /// Page handler called when the browser window changes size: draws the map in the new size.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="width">new width of the map in pixels</param>
        /// <param name="height">new height of the map in pixels</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetResize(string gis_id, string width, string height)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync;
            // the size comes with the request (a static field would be shared by all users)
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                if (int.TryParse(width, out int w) && int.TryParse(height, out int h) && (w > 0) && (h > 0))
                {
                    v.Width = w;
                    v.Height = h;
                }
                if (!string.IsNullOrEmpty(width))
                    v.RestrictedDrag = false;

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Attaches the scale bar to the map viewer.
        /// </summary>
        /// <param name="sender">the scale bar</param>
        /// <param name="e">not used</param>
        private void GISScale_Load(object sender, EventArgs e)
        {
            TGIS_ScaleWeb scale = (TGIS_ScaleWeb)sender;
            //GIS = _gisService.ViewerControl("GIS");

            scale.GIS_Viewer = GIS;
        }


        /// <summary>
        /// Finds the county under the click, zooms to it and sends its attributes to the page.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the point of the click in the map image</param>
        private void GIS_Click(object sender, ImageClickEventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            uid = GIS.Locate("counties", e.X, e.Y);

            if (uid != 0)
            {
                GIS.FitScope("counties", $"GIS_UID={uid}");
                GIS.Zoom *= 0.75;

                GIS.SetParameters("County", GIS.Field("counties", uid, "COUNTY"));
                GIS.SetParameters("Region", GIS.Field("counties", uid, "DNR_REGN"));
                GIS.SetParameters("Population", GIS.Field("counties", uid, "POPULATN"));
            }
        }

        /// <summary>
        /// Opens the project.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\locateCounty.ttkgp"));
        }
    }
}
