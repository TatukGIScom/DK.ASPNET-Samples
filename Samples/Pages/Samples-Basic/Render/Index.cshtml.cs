/* Render sample - demonstrates a thematic map with a legend and printing it to PDF, with TatukGIS Developer
   Kernel for ASP.NET Core.

   What the sample shows:
     - a map of a district of Poland drawn with the styles kept in the project file
     - a legend control that lists the layers of the map
     - a "Print" button: the server prints the map with a print template to a PDF file and the page opens it
     - the PDF is drawn by the PDF renderer of the DK, on Windows, Linux and macOS; the template
       (App_Data\Poland\printtemplate.tpl) places the logo (PNG), the title, the map and the legend on an A4 page

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.Open: opens a project file (.ttkgp) with the layers and their styles
     - TGIS_LegendWeb: the legend control attached to the viewer with GIS_Viewer
     - TGIS_ViewerWeb.PrintPdf: prints the map with a template (.tpl) and a title, returns the URL of the file
     - TGIS_ViewerWeb.SetParameters: sends a value (the URL of the PDF) to the page
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Threading.Tasks;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_Basic.Render
{
    /// <summary>
    /// Render page: a thematic map of a district of Poland with a legend and printing to PDF.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;
        /// <summary>
        /// The legend of the map.
        /// </summary>
        public TGIS_LegendWeb GIS_Legend;

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// Page handler of the Print button: prints the map to a PDF file and sends its URL to the page.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <returns>the answer of the viewer with the PdfUrl parameter, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetPrint(string gis_id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                var tpl = v.MapContentRootPath(@"\App_Data\Poland\printtemplate.tpl");
                var title = "Rendering of district|TatukGIS Developer Kernel for ASP.NET";
                var file = v.PrintPdf(tpl, title);

                v.SetParameters("PdfUrl", file);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Prepares the viewer and the legend.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;

            GIS_Legend = _gisService.LegendControl("GIS_Legend");
            GIS_Legend.Load += GISLegend_Load;
        }

        /// <summary>
        /// Attaches the legend to the map viewer.
        /// </summary>
        /// <param name="sender">the legend</param>
        /// <param name="e">not used</param>
        private void GISLegend_Load(object sender, EventArgs e)
        {
            TGIS_LegendWeb legend = (TGIS_LegendWeb)sender;

            legend.GIS_Viewer = GIS;
        }

        /// <summary>
        /// Opens the project.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\render.ttkgp"));
        }
    }
}
