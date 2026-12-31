/* Photo sample - demonstrates changing how an aerial photograph is shown, with TatukGIS Developer Kernel for
   ASP.NET Core.

   What the sample shows:
     - one photograph shown in seven ways chosen from a list: normal, color corrected, histogram enhanced,
       inverted, only the blue channel, black and white colorized, with transparent colors
     - each way is a project file with other pixel parameters of the same layer
     - a change in the list sends a page handler request and the map is drawn again

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.Open: opens a project file (.ttkgp)
     - pixel layer parameters kept in the project: color correction, histogram, channels, transparent colors
     - IGIS_Service.UseViewerAsync, PreRender, PostResponse: change and draw the map in a page handler
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_Basic.Photo
{
    /// <summary>
    /// Photo page: an aerial photograph with a list of ways to show it.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The names of the ways to show the photograph, in the order of the projects in LoadAnalysis.
        /// </summary>
        private readonly string[] analysis = {
            "Normal",
            "Colors corrected",
            "Histogram enhance",
            "Inverted",
            "Only Blue channel",
            "B&W and colorized",
            "Transparent"
        };

        /// <summary>
        /// The ways for the list of the page.
        /// </summary>
        public List<SelectListItem> AnalysisList { get; set; }

        /// <summary>
        /// The way shown on the map.
        /// </summary>
        public string SelectedAnalysis { get; set; }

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
        /// Page handler called by the list: opens the project of the chosen way and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="name">name of the way from the list</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetUpdateAnalysis(string gis_id, string name)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                SelectedAnalysis = name;

                LoadAnalysis(v, Array.IndexOf(analysis, name));
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Opens the project of a way to show the photograph.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="idx">index of the way in the list; an unknown way opens the normal photograph</param>
        private void LoadAnalysis(TGIS_ViewerWeb GIS, int idx)
        {
            switch (idx)
            {
                case 1:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data\Colorize\photoColorCorrected.ttkgp")); break;
                case 2:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data/Colorize/photoHistogram.ttkgp")); break;
                case 3:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data/Colorize/photoInverted.ttkgp")); break;
                case 4:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data/Colorize/photoBlueChannel.ttkgp")); break;
                case 5:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data/Colorize/photoColorized_Bw.ttkgp")); break;
                case 6:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data/Colorize/photoTransparent.ttkgp")); break;
                default:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data/Colorize/photoNormal.ttkgp")); break;
            }
        }

        /// <summary>
        /// Fills the list of ways and prepares the viewer.
        /// </summary>
        public void OnGet()
        {
            AnalysisList = new List<SelectListItem>();
            foreach (var item in analysis)
            {
                AnalysisList.Add(new SelectListItem() { Value = item, Text = item });
            }

            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Opens the project with the normal photograph.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Open(GIS.MapContentRootPath(@"\App_Data/Colorize/photoNormal.ttkgp"));
        }
    }
}
