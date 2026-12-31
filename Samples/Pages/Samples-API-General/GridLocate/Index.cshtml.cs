/* GridLocate sample - demonstrates reading the value of a grid at a point, with TatukGIS Developer Kernel
   for ASP.NET Core.

   What the sample shows:
     - an elevation grid (ArcInfo binary grid, .adf) of San Bernardino County drawn with colors
     - a click on the map reads the height and the color of the cell under the mouse
     - the color, its RGB values and the height are shown on the page; outside the grid it shows "No data"

   Key TatukGIS API concepts shown here:
     - TGIS_LayerPixel: a raster or grid layer
     - TGIS_ViewerWeb.ScreenToMap: the map point of a point of the map image
     - TGIS_LayerPixel.Locate: the shown color and the native values (the height) of the cell at a point
     - TGIS_ViewerWeb.SetParameters: sends values to the page
*/

using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Drawing;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.GridLocate
{
    /// <summary>
    /// GridLocate page: an elevation grid that shows the height under a click.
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
        /// Prepares the viewer: the grid is opened on Load, clicks are handled by GIS_Click.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            GIS.Click += GIS_Click;
        }

        /// <summary>
        /// Reads the color and the height of the cell under the click and sends them to the page.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the point of the click in the map image</param>
        private static void GIS_Click(object sender, ImageClickEventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            if (GIS.IsEmpty) return;
            TGIS_LayerPixel ll = (TGIS_LayerPixel)GIS.Items[0];
            TGIS_Point ptg = GIS.ScreenToMap(new Point(e.X, e.Y));

            TGIS_Color rgbMapped = new TGIS_Color();
            double[] nativesVals = new double[10];
            bool bT = false;

            string ColorCell = "";
            string RGBCell = "";
            string HeightCell = "";

            if (ll.Locate(ptg, ref rgbMapped, ref nativesVals, ref bT))
            {
                ColorCell = ColorTranslator.ToHtml(System.Drawing.Color.FromArgb(rgbMapped.R, rgbMapped.G, rgbMapped.B));
                RGBCell = String.Format("RGB :  {0} , {1} , {2}", rgbMapped.R, rgbMapped.G, rgbMapped.B);
                HeightCell = String.Format("HEIGHT : {0:0.00} m", nativesVals[0]);
            }
            else
            {
                ColorCell = ColorTranslator.ToHtml(System.Drawing.Color.FromArgb(255, 255, 255));
                RGBCell = "";
                HeightCell = "No data";
            };
            GIS.SetParameters("ColorCell", ColorCell);
            GIS.SetParameters("RGBCell", RGBCell);
            GIS.SetParameters("HeightCell", HeightCell);
        }

        /// <summary>
        /// Opens the elevation grid.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\California\San Bernardino\NED\w001001.adf"));
        }
    }
}
