/* MiniMap sample - demonstrates an overview map that shows and moves the area of the main map, with TatukGIS
   Developer Kernel for ASP.NET Core.

   What the sample shows:
     - two viewers on one page: the main map of Poland and a small overview map of the whole country
     - a gray half transparent rectangle on the overview map shows the visible area of the main map; it
       follows each zoom and move of the main map
     - a click on the overview map moves the main map to that point
     - a legend control for the main map

   Key TatukGIS API concepts shown here:
     - IGIS_Service.ViewerControl: more than one viewer on a page, each with its own id
     - TGIS_ViewerWeb.VisibleExtent: the visible area of a map
     - TGIS_ViewerWeb.ScreenToMap, MapToScreen, CenterEx: from a click on one map to the center of the other
     - TGIS_Shape.Lock, AddPart, AddPoint, Unlock: build a polygon point by point
     - TGIS_ViewerWeb.Paint: draws the rectangle again after each paint of the main map
*/

using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Drawing;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.MiniMap
{
    /// <summary>
    /// MiniMap page: a map of Poland with an overview map and a legend.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// The main map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;
        /// <summary>
        /// The overview map viewer.
        /// </summary>
        public TGIS_ViewerWeb GISm;
        /// <summary>
        /// The legend of the main map.
        /// </summary>
        public TGIS_LegendWeb GIS_Legend;

        /// <summary>
        /// Prepares both viewers and the legend; the overview map is built on its Load, a click on it moves the main map.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;

            GISm = _gisService.ViewerControl("GISm");
            GISm.Load += (s, e) =>
            {
                // the outline of the country
                TGIS_LayerVector llm = new TGIS_LayerSHP();
                llm.Path = GIS.MapContentRootPath(@"\App_Data\Poland\DCW\country.shp");
                llm.Name = "states1";
                llm.UseConfig = false;
                llm.Params.Area.OutlineWidth = 2;
                llm.Params.Area.OutlineColor = TGIS_Color.FromRGB(100, 100, 100);
                llm.Params.Area.Color = TGIS_Color.FromRGB(180, 220, 180);
                GISm.Add(llm);

                //add minimap transparent rectangle layer (extent)
                TGIS_LayerVector lv = new TGIS_LayerVector();
                lv.Transparency = 30;
                lv.Params.Area.Color = TGIS_Color.FromRGB(100, 100, 100);
                lv.Params.Area.OutlineColor = TGIS_Color.FromRGB(60, 60, 60);
                lv.Params.Area.OutlineWidth = -2;
                lv.Name = "minimap_rect";
                GISm.Add(lv);

                MakeRectangle(GISm, GIS.VisibleExtent);
                GISm.FullExtent();

                // attach after GISm loading
                GIS.Paint += GIS_Paint;
            };

            GISm.Click += (s, e) =>
            {
                //get central point
                Point pm = new Point(e.X, e.Y);
                TGIS_Point p_gis = GISm.ScreenToMap(pm);
                Point pb = GIS.MapToScreen(p_gis);
                GIS.CenterEx(pb.X, pb.Y);

                // call GIS_Paint
                GIS.PreRender(EventArgs.Empty);
            };

            GIS_Legend = _gisService.LegendControl("GIS_Legend");
            GIS_Legend.Load += GISLegend_Load;
        }

        /// <summary>
        /// Attaches the legend to the main map viewer.
        /// </summary>
        /// <param name="sender">the legend</param>
        /// <param name="e">not used</param>
        private void GISLegend_Load(object sender, EventArgs e)
        {
            TGIS_LegendWeb legend = (TGIS_LegendWeb)sender;

            legend.GIS_Viewer = GIS;
        }

        /// <summary>
        /// Opens the project of the main map and zooms in.
        /// </summary>
        /// <param name="sender">the main viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\DCW\poland.ttkgp"));
            GIS.Zoom *= 4;
        }

        /// <summary>
        /// Draws the main map and moves the rectangle of the overview map to its visible area.
        /// </summary>
        /// <param name="sender">the main viewer</param>
        /// <param name="e">the paint data</param>
        /// <param name="args">not used</param>
        private void GIS_Paint(object sender, PaintEventArgs e, EventArgs args)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Draw();
            MakeRectangle(GISm, GIS.VisibleExtent);
        }

        /// <summary>
        /// Replaces the rectangle of the overview map with a polygon of an extent.
        /// </summary>
        /// <param name="gis">the overview viewer</param>
        /// <param name="ex">the visible area of the main map</param>
        private static void MakeRectangle(TGIS_ViewerWeb gis, TGIS_Extent ex)
        {
            TGIS_LayerVector lv = (TGIS_LayerVector)gis.Get("minimap_rect");

            lv.RevertAll();
            TGIS_Shape minishp = lv.CreateShape(TGIS_ShapeType.Polygon);

            TGIS_Point ptg1 = TGIS_Utils.GisPoint(ex.XMin, ex.YMin);
            TGIS_Point ptg2 = TGIS_Utils.GisPoint(ex.XMax, ex.YMin);
            TGIS_Point ptg3 = TGIS_Utils.GisPoint(ex.XMax, ex.YMax);
            TGIS_Point ptg4 = TGIS_Utils.GisPoint(ex.XMin, ex.YMax);

            minishp.Lock(TGIS_Lock.Extent);
            minishp.AddPart();
            minishp.AddPoint(ptg1);
            minishp.AddPoint(ptg2);
            minishp.AddPoint(ptg3);
            minishp.AddPoint(ptg4);
            minishp.Unlock();
            lv.AddShape(minishp);

            gis.Draw();
        }
    }
}
