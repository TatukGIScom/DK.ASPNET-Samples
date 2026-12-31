/* PixelEdit sample - demonstrates reading the cells of an elevation grid along a line and inside a polygon,
   with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - an elevation grid with a line and a polygon over it
     - "Profile": the height of each cell under the line with its distance from the start of the line
     - "Min/Max": the lowest and the highest cell inside the polygon, marked with crosses on the map
     - the values are sent to the page and shown in a text box

   Key TatukGIS API concepts shown here:
     - TGIS_LayerPixel.Loop: the cells (TGIS_PixelItem) along a shape or inside a shape
     - TGIS_PixelItem: Value, Distance and Center of a cell
     - TGIS_LayerVector.CreateShape, AddPart, AddPoint: point shapes for the found cells
     - TGIS_LayerVector.RevertAll: drops the changes of the shapes (the selection of the last run)
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Text;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.PixelEdit
{
    /// <summary>
    /// PixelEdit page: an elevation grid with a height profile and the lowest and highest cell.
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
        /// Prepares the viewer: the project is opened on Load.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Opens the project with the grid, the line and the polygon.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\PixelEdit\grid.ttkproject"));
        }

        /// <summary>
        /// Page handler of the Profile button: reads the heights along the line.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <returns>the answer of the viewer with the Memo parameter, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetProfileClick(string gis_id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                GetProfile(v);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Page handler of the Min/Max button: finds the lowest and the highest cell inside the polygon.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <returns>the answer of the viewer with the Memo parameter, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetMinMaxClick(string gis_id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                GetMinMax(v);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Removes the result of the last run: the layer with the crosses and the selection of the line and the polygon.
        /// </summary>
        /// <param name="gis">the viewer</param>
        private static void ClearViewer(TGIS_ViewerWeb gis)
        {
            if (gis.Get("temp") != null)
                gis.Delete("temp");
            TGIS_LayerVector lv = (TGIS_LayerVector)gis.Get("polygon");
            lv.RevertAll();

            lv = (TGIS_LayerVector)gis.Get("line");
            lv.RevertAll();
        }

        /// <summary>
        /// Selects the line and sends the distance and the height of each cell under it to the page.
        /// </summary>
        /// <param name="gis">the viewer</param>
        private static void GetProfile(TGIS_ViewerWeb gis)
        {
            ClearViewer(gis);
            TGIS_LayerPixel lp = (TGIS_LayerPixel)gis.Get("elevation");
            TGIS_LayerVector lv = (TGIS_LayerVector)gis.Get("line");
            TGIS_Shape shp = lv.GetShape(1).MakeEditable();
            shp.IsSelected = true;

            StringBuilder sb = new StringBuilder();

            foreach (TGIS_PixelItem px in lp.Loop(0, shp, false))
                sb.Append(String.Format("Distance: {0}, Height: {1}\n", px.Distance, px.Value));

            gis.SetParameters("Memo", sb.ToString());
        }

        /// <summary>
        /// Selects the polygon, finds its lowest and highest cell, marks them with crosses and sends them to the page.
        /// </summary>
        /// <param name="gis">the viewer</param>
        private static void GetMinMax(TGIS_ViewerWeb gis)
        {
            ClearViewer(gis);
            TGIS_LayerPixel lp = (TGIS_LayerPixel)gis.Get("elevation");
            TGIS_LayerVector lv = (TGIS_LayerVector)gis.Get("polygon");
            TGIS_Shape shp = lv.GetShape(1).MakeEditable();
            shp.IsSelected = true;

            double dmax = -1.0E+38;
            double dmin = 1.0E+38;
            TGIS_Point ptmin = new TGIS_Point(0, 0);
            TGIS_Point ptmax = new TGIS_Point(0, 0);

            foreach (TGIS_PixelItem px in lp.Loop(shp.Extent, 0, shp, "T", false))
            {
                if (px.Value < dmin)
                {
                    dmin = px.Value;
                    ptmin = px.Center;
                }

                if (px.Value > dmax)
                {
                    dmax = px.Value;
                    ptmax = px.Center;
                }
            }

            TGIS_LayerVector ltmp = new TGIS_LayerVector();
            ltmp.CS = lp.CS;
            ltmp.Name = "temp";
            gis.Add(ltmp);

            ltmp.Params.Marker.Style = TGIS_MarkerStyle.Cross;
            ltmp.Params.Marker.Size = -10;
            ltmp.Params.Marker.Color = TGIS_Color.Black;

            TGIS_Shape shptmp = ltmp.CreateShape(TGIS_ShapeType.Point);
            shptmp.AddPart();
            shptmp.AddPoint(ptmin);

            shptmp = ltmp.CreateShape(TGIS_ShapeType.Point);
            shptmp.AddPart();
            shptmp.AddPoint(ptmax);

            gis.InvalidateWholeMap();

            StringBuilder sb = new StringBuilder();
            sb.Append(String.Format("Min: {0}, Location: {1} {2}\n", dmin, ptmin.X, ptmin.Y));
            sb.Append(String.Format("Max: {0}, Location: {1} {2}\n", dmax, ptmax.X, ptmax.Y));

            gis.SetParameters("Memo", sb.ToString());
        }
    }
}
