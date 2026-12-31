/* Navigation sample - demonstrates navigation that never waits for the server, and the events of the viewer, with
   TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - a drag, the wheel, a double click, a pinch and the arrow keys move the map at once, from the image the browser
       has; the view is asked for when the gesture ends, and a newer view replaces the request of an older one, which
       the server then does not draw, or stops drawing
     - with "Slow drawing" each drawing of the server takes a second and a half: navigate quickly and count the
       replaced requests
     - the events of the viewer in a log: mouse events with the map point, the view during a gesture, the extent
       after an answer, the start and the end of each request with how it ended
     - the viewer kept from its own actions: no zoom by a double click or the wheel, no keys
     - a right click shows the point in degrees, minutes and seconds in a popup

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.AddEventListener; TGIS_ViewerEvent Screen, Map, Extent, Final, Status, PreventDefault (JavaScript)
     - TGIS_ViewerWeb.EnableKeyboard, DisableKeyboard, ShowPopup, GetScaleText (JavaScript)
     - TGIS_Utils.FormatLatitude, FormatLongitude (JavaScript)
     - TGIS_ViewerWeb.BeforePaintRenderer, IGIS_Viewer.Interrupted, IGIS_Service.UseViewerAsync in a page
       handler (server)
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Threading;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.Navigation
{
    /// <summary>
    /// Navigation page: a map of San Bernardino with streets, an aerial photo and terrain.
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
        /// Page handler: each drawing of the map takes its time, or is as fast as it can be.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="on">true: each drawing waits a second and a half</param>
        /// <returns>the state set; NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetSlow(string gis_id, bool on)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change it inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                v.BeforePaintRenderer -= SlowDraw;
                if (on)
                    v.BeforePaintRenderer += SlowDraw;
                return on;
            }, HttpContext));
        }

        /// <summary>
        /// Waits a second and a half before the map is drawn, as a big map would take its time. The wait ends
        /// when the drawing is interrupted: the browser aborted the request because a newer view replaced it.
        /// </summary>
        /// <param name="sender">the viewer that draws</param>
        /// <param name="e">not used</param>
        private static void SlowDraw(object sender, TGIS_RendererEventArgs e)
        {
            IGIS_Viewer viewer = sender as IGIS_Viewer;
            for (int i = 0; i < 30; i++)
            {
                if ((viewer != null) && viewer.Interrupted())
                    return;
                Thread.Sleep(50);
            }
        }

        /// <summary>
        /// Opens the map of San Bernardino.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\California\California.ttkgp"));
        }
    }
}
