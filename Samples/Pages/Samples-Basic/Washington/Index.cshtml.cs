/* Washington sample - demonstrates showing and hiding layers of a map, with TatukGIS Developer Kernel for
   ASP.NET Core.

   What the sample shows:
     - an aerial photograph (DOQQ) and vector layers of the US Census TIGER data (water, lines, labels)
     - three choices: only the photograph, only the TIGER layers, or both
     - the photograph is kept in a SQLite pixel store (.ttkps), read directly on Windows and through ADO.NET
       on Linux (a second project file)

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.Get, TGIS_Layer.Active: find a layer by name and show or hide it
     - IGIS_Service.UseViewerAsync, PreRender, PostResponse: change and draw the map in a page handler
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_Basic.Washington
{
    /// <summary>
    /// Washington page: an aerial photograph and TIGER layers with a choice of what to show.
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
        /// Page handler called by the choice: shows the chosen layers and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="name">DOQQ, Tiger or Both</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetUpdateVisible(string gis_id, string name)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                SetupLayers(v, name);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Shows the layers of a choice and hides the others.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="name">DOQQ (the photograph), Tiger (water, lines, labels) or Both</param>
        private void SetupLayers(TGIS_ViewerWeb GIS, string name)
        {
            GIS.Get("photo").Active = false;
            GIS.Get("water").Active = false;
            GIS.Get("lines").Active = false;
            GIS.Get("water_labels").Active = false;

            if (name == "DOQQ")
            {
                GIS.Get("photo").Active = true;
            }
            if (name == "Tiger")
            {
                GIS.Get("water").Active = true;
                GIS.Get("lines").Active = true;
                GIS.Get("water_labels").Active = true;
            }
            if (name == "Both")
            {
                GIS.Get("photo").Active = true;
                GIS.Get("water").Active = true;
                GIS.Get("lines").Active = true;
                GIS.Get("water_labels").Active = true;
            }
        }

        /// <summary>
        /// Prepares the viewer.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Opens the project (the pixel store directly on Windows, through ADO.NET on Linux).
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Washington\washington.ttkgp"));
            else
                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Washington\washington_adonet.ttkgp"));
        }
    }
}
