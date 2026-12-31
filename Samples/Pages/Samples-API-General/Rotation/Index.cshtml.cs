/* Rotation sample - demonstrates rotating the map, with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - a map of Poland from the Digital Chart of the World
     - an angle in degrees typed on the page; the Rotate button sends it and the server draws the map rotated
       around the center of the map

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.RotationPoint: the map point the map turns around
     - TGIS_ViewerWeb.RotationAngle: the angle in radians
     - TGIS_Utils.GisCenterPoint: the center of an extent
     - IGIS_Service.UseViewerAsync, PreRender, PostResponse: change and draw the map in a page handler
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.Rotation
{
    /// <summary>
    /// Rotation page: a map of Poland that turns by an angle chosen on the page.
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
            GIS.Clear();
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Opens the project, sets the center of the map as the rotation point and zooms in twice.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\DCW\poland.ttkgp"));

            //Set a rotation point in central point of extent
            GIS.RotationPoint = TGIS_Utils.GisCenterPoint(GIS.Extent);

            GIS.RotationAngle = 0;

            GIS.FullExtent();
            GIS.Zoom *= 2;
        }

        /// <summary>
        /// Page handler called by the Rotate button: rotates the map and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="angle">the angle in degrees</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetRotation(string gis_id, double angle)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                v.RotationAngle = angle * (Math.PI / 180);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

    }
}
