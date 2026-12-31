/* SplitbyArc sample - demonstrates splitting a polygon with a line, with TatukGIS Developer Kernel for
   ASP.NET Core.

   What the sample shows:
     - a polygon; each click on the map adds a point to the splitting line (the first point is marked)
     - "Split" cuts the polygon with the line; the parts get random colors and their number is shown
     - "Reset" removes the line and the parts
     - the line is kept between requests as WKT text in the user's viewer (ViewState)

   Key TatukGIS API concepts shown here:
     - TGIS_Topology.SplitByArc: the parts of a polygon cut by a line
     - TGIS_Utils.GisCreateShapeFromWKT, TGIS_Shape.ExportToWKT: a shape from WKT text and back
     - TGIS_LayerVector: in-memory layers for the line and for the parts
     - TGIS_ViewerWeb.Paint: the line and the parts are drawn again on each paint
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Collections;
using System.Drawing;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.SplitbyArc
{
    /// <summary>
    /// SplitbyArc page: a polygon split by a line drawn with clicks.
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

        // the line a user draws and the result of the split: kept in the user's viewer (ViewState), static fields
        // would be shared by all users
        /// <summary>
        /// The line of one user as WKT, its first point as WKT and the parts of the last split.
        /// </summary>
        private sealed class SplitState
        {
            public string WKTLine = "";
            public string WKTPoint = "";
            public IList Shapes;
        }

        /// <summary>
        /// The line and the parts of the user of a viewer, created on the first use.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the state kept in the ViewState of the viewer</returns>
        private static SplitState State(TGIS_ViewerWeb _gis)
        {
            if (_gis.ViewState["split"] is not SplitState state)
                _gis.ViewState["split"] = state = new SplitState();
            return state;
        }

        /// <summary>
        /// Prepares the viewer: the polygon is opened on Load, clicks add points, Paint draws the line and the parts.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            GIS.Click += GIS_Click;
            GIS.Paint += GIS_Paint;
        }

        /// <summary>
        /// Draws the line and the parts of the last split before the map is drawn.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the paint data</param>
        /// <param name="args">not used</param>
        private void GIS_Paint(object sender, PaintEventArgs e, EventArgs args)
        {
            // draw the line and the parts of the polygon
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            SplitState state = State(GIS);
            var wkt_point = state.WKTPoint;

            DrawWKTLine(GIS, state.WKTLine, ref wkt_point);
            DrawDivPolygons(GIS, state.Shapes);

            state.WKTPoint = wkt_point;

            GIS.Draw();
        }

        /// <summary>
        /// Page handler of the Split button: cuts the polygon with the line and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetSplitClick(string gis_id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                SplitState state = State(v);
                var wkt_line = state.WKTLine;
                var wkt_point = state.WKTPoint;

                if (!string.IsNullOrEmpty(wkt_line))
                    state.Shapes = SetTopology(v, ref wkt_line, ref wkt_point);

                state.WKTLine = wkt_line;
                state.WKTPoint = wkt_point;

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Page handler of the Reset button: removes the line and the parts.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetResetClick(string gis_id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                v.ViewState["split"] = new SplitState();
                TGIS_LayerVector layerArc = (TGIS_LayerVector)v.Get("arc");
                layerArc.RevertShapes();
                TGIS_LayerVector layerObj = (TGIS_LayerVector)v.Get("Splits");
                layerObj.RevertShapes();

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Adds the point of the click to the line of the user.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the point of the click</param>
        private static void GIS_Click(object sender, ImageClickEventArgs e)
        {
            SplitState state = State((TGIS_ViewerWeb)sender);
            var wkt_line = state.WKTLine;
            var wkt_point = state.WKTPoint;

            PrepareLine(sender, e, ref wkt_line, ref wkt_point);

            state.WKTLine = wkt_line;
            state.WKTPoint = wkt_point;
        }

        /// <summary>
        /// Opens the polygon and adds the in-memory layers for the line and for the parts.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Topology\topology3.shp"));

            TGIS_LayerVector layerPolygon = (TGIS_LayerVector)GIS.Items[0];
            layerPolygon.Params.Area.OutlineColor = TGIS_Color.FromRGB(180, 180, 180);
            layerPolygon.Params.Area.Color = TGIS_Color.FromRGB(220, 220, 220);

            // get polygon to split 
            TGIS_Shape shpPolygon = layerPolygon.GetShape(1).MakeEditable();

            // create layer for line
            TGIS_LayerVector layerArc = new TGIS_LayerVector();

            layerArc.Params.Line.Color = TGIS_Color.FromRGB(200, 56, 36);
            layerArc.Params.Line.Width = 25;
            layerArc.Name = "arc";
            GIS.Add(layerArc);

            // create layer for new shapes - after split 
            TGIS_LayerVector layerObj = new TGIS_LayerVector();
            layerObj.Name = "Splits";
            GIS.Add(layerObj);

            GIS.FullExtent();
        }

        /// <summary>
        /// Adds a point to the line: the first point is kept as a point, later points make a line.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the point of the click</param>
        /// <param name="wkt_line">the line as WKT, changed</param>
        /// <param name="wkt_point">the first point as WKT, changed</param>
        private static void PrepareLine(object sender, ImageClickEventArgs e, ref string wkt_line, ref string wkt_point)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            TGIS_LayerVector layerArc = (TGIS_LayerVector)GIS.Get("arc");

            Point p;
            TGIS_Point p_gis;
            TGIS_Shape shp;

            if (!string.IsNullOrEmpty(wkt_line))
            {
                // create a line from WKT 
                shp = TGIS_Utils.GisCreateShapeFromWKT(wkt_line);
                shp = layerArc.AddShape(shp);
            }
            else
            {
                // create shapes from first point as point and line 
                shp = layerArc.CreateShape(TGIS_ShapeType.Arc);
                shp.Lock(TGIS_Lock.Projection);
                shp.AddPart();
                shp.Unlock();
                TGIS_Shape shp2 = layerArc.CreateShape(TGIS_ShapeType.Point);
                shp2.Lock(TGIS_Lock.Projection);
                shp2.AddPart();
                p = new Point(e.X, e.Y);
                p_gis = GIS.ScreenToMap(p);
                shp2.AddPoint(TGIS_Utils.GisPoint(p_gis.X, p_gis.Y));
                shp2.Unlock();
                //save a point as WKT 
                wkt_point = shp2.ExportToWKT();
                shp2.Delete();
            }

            //add point to line 
            p = new Point(e.X, e.Y);
            p_gis = GIS.ScreenToMap(p);
            shp.Lock(TGIS_Lock.Projection);
            shp.AddPoint(TGIS_Utils.GisPoint(p_gis.X, p_gis.Y));
            shp.Unlock();

            // save a line as WKT 
            wkt_line = shp.ExportToWKT();
            shp.Delete();
        }

        /// <summary>
        /// Cuts the polygon with the line and gives the parts random colors.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="wkt_line">the line as WKT</param>
        /// <param name="wkt_point">the first point as WKT</param>
        /// <returns>the parts of the polygon; null when there is no line or SplitByArc gives none</returns>
        private static IList SetTopology(object sender, ref string wkt_line, ref string wkt_point)
        {
            IList shape_list = null;
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            TGIS_LayerVector layerObj = (TGIS_LayerVector)GIS.Get("Splits");

            if (!string.IsNullOrEmpty(wkt_line))
            {

                TGIS_Shape shpArc = TGIS_Utils.GisCreateShapeFromWKT(wkt_line);
                shpArc = layerObj.AddShape(shpArc);

                // draw a line when its length is not 0
                if (shpArc.Length() > 0)
                    wkt_point = "";
                else
                    DrawWKTPoint(sender, wkt_point);

                TGIS_LayerVector layerPolygon = (TGIS_LayerVector)GIS.Items[0];
                TGIS_Shape shpPolygon = layerPolygon.GetShape(1);

                TGIS_Topology tpl = new TGIS_Topology();
                shape_list = tpl.SplitByArc(shpPolygon, (TGIS_ShapeArc)shpArc, true);

                // set color to new polygons 
                Random rnd = new Random();
                if (shape_list != null)
                {
                    for (int n = 0; n < shape_list.Count; n++)
                    {

                        ((TGIS_Shape)shape_list[n]).Params.Area.Color = TGIS_Color.FromRGB((byte)rnd.Next(255), (byte)rnd.Next(255), (byte)rnd.Next(255));
                    }
                };
                shpArc.Delete();
            }
            return shape_list;
        }

        /// <summary>
        /// Draws the first point of the line.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="wkt_point">the point as WKT</param>
        private static void DrawWKTPoint(object sender, string wkt_point)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            TGIS_LayerVector layerObj = (TGIS_LayerVector)GIS.Get("Splits");

            //draw first point of line or area 
            if (!string.IsNullOrEmpty(wkt_point))
            {
                TGIS_Shape shp = TGIS_Utils.GisCreateShapeFromWKT(wkt_point);
                layerObj.AddShape(shp);

                //Add color to point 
                layerObj.Params.Marker.Color = TGIS_Color.FromRGB(200, 56, 36);
                layerObj.Params.Marker.Style = TGIS_MarkerStyle.Circle;
                layerObj.Params.Marker.Size = -7;
                layerObj.Params.Marker.OutlineColor = TGIS_Color.FromRGB(200, 56, 36);
                layerObj.Params.Marker.OutlineWidth = -1;
            }
        }

        /// <summary>
        /// Draws the line, or only its first point while it has one point.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="wkt_line">the line as WKT</param>
        /// <param name="wkt_point">the first point as WKT</param>
        private static void DrawWKTLine(object sender, string wkt_line, ref string wkt_point)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            TGIS_LayerVector layerArc = (TGIS_LayerVector)GIS.Get("arc");

            if (!string.IsNullOrEmpty(wkt_line))
            {
                TGIS_Shape shp = TGIS_Utils.GisCreateShapeFromWKT(wkt_line);
                shp = layerArc.AddShape(shp);

                // draw a line when its length is not 0
                if (shp.Length() > 0)
                    wkt_point = "";
                else
                    DrawWKTPoint(sender, wkt_point);
            }
        }

        /// <summary>
        /// Puts the parts into the layer of the parts and sends their number to the page.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="shape_list">the parts, null for none</param>
        private static void DrawDivPolygons(object sender, IList shape_list)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            TGIS_LayerVector layerObj = (TGIS_LayerVector)GIS.Get("Splits");

            if (shape_list == null)
            {
                GIS.SetParameters("SplitResult", "Shapes after split: 0");
                return;
            }

            for (int n = 0; n < shape_list.Count; n++)
                layerObj.AddShape((TGIS_Shape)shape_list[n]);

            GIS.SetParameters("SplitResult", "Shapes after split: " + shape_list.Count.ToString());
        }
    }
}
