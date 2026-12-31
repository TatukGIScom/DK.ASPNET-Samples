/* SelectBy sample - demonstrates selecting shapes with a line, a circle or a rectangle, with TatukGIS
   Developer Kernel for ASP.NET Core.

   What the sample shows:
     - the counties of California; the page chooses the selecting shape: a line, a circle or a rectangle
     - two clicks give the shape: the ends of the line, the center and a point of the circle, or two corners
       of the rectangle; a third click starts again
     - the counties the shape crosses are selected and their names listed under the map
     - the points of each user are kept in the user's viewer (ViewState)

   Key TatukGIS API concepts shown here:
     - TGIS_LayerVector.CreateShape: a line, a point or a polygon in an in-memory layer
     - TGIS_Topology.MakeBuffer: a circle as the buffer of a point (9 vertices in a quarter of the circle)
     - TGIS_Utils.GisPoint2Point: the distance between two points (the radius)
     - TGIS_LayerVector.Loop with GIS_RELATE_INTERSECT: the shapes that cross another shape
     - TGIS_ViewerWeb.SetParameters: sends the names (as JSON) to the page
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.Json;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.SelectBy
{
    /// <summary>
    /// SelectBy page: the counties of California selected by a line, a circle or a rectangle.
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

        // the chosen option and the points a user clicks: kept in the user's viewer (ViewState), static fields
        // would be shared by all users
        /// <summary>
        /// The selecting shape of one user (1 line, 2 circle, 3 rectangle) and its clicked points.
        /// </summary>
        private sealed class SelectState
        {
            public int Options = 1;
            public int PointsCount;
            public readonly TGIS_Point[] Points = new TGIS_Point[2];
        }

        /// <summary>
        /// The selecting state of the user of a viewer, created on the first use.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the state kept in the ViewState of the viewer</returns>
        private static SelectState State(TGIS_ViewerWeb _gis)
        {
            if (_gis.ViewState["select"] is not SelectState state)
                _gis.ViewState["select"] = state = new SelectState();
            return state;
        }

        /// <summary>
        /// Prepares the viewer: the counties are added on Load, clicks add points, Paint draws and selects.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear(); // clears the ViewState as well: the page starts with no points and the first option
            GIS.Load += GIS_Load;
            GIS.Click += GIS_Click;
            GIS.Paint += GIS_Paint;
        }

        /// <summary>
        /// Page handler of the shape choice: sets the selecting shape, drops the points and the selection.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="option">1 line, 2 circle, 3 rectangle</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetOptionsClick(string gis_id, int option)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                SelectState state = State(v);
                state.Options = option;
                state.PointsCount = 0;

                if (v.Get("counties") is TGIS_LayerVector ll)
                    ll.DeselectAll();

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Draws the selecting shape and selects the counties before the map is drawn.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the paint data</param>
        /// <param name="args">not used</param>
        private static void GIS_Paint(object sender, PaintEventArgs e, EventArgs args)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            SelectState state = State(GIS);

            DrawSelectedPoly(GIS, state.Points, state.PointsCount, state.Options);

            GIS.Draw();
        }

        /// <summary>
        /// Adds the point of the click (two at most); a third click drops the points.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the point of the click</param>
        private static void GIS_Click(object sender, ImageClickEventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            SelectState state = State(GIS);

            if (state.PointsCount < 2)
            {
                state.Points[state.PointsCount] = GIS.ScreenToMap(new Point(e.X, e.Y));
                state.PointsCount++;
            }
            else
                state.PointsCount = 0;

            GIS.SetParameters("PointsCount", state.PointsCount.ToString());
        }

        /// <summary>
        /// Adds the counties and the in-memory layer for the selecting shape.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            // add new layers
            var path = GIS.MapContentRootPath(@"\App_Data\California\Counties.shp");
            TGIS_LayerVector ll = (TGIS_LayerVector)TGIS_Utils.GisCreateLayer("counties", path);
            ll.Name = "counties";
            ll.UseConfig = false;
            ll.Params.Area.OutlineWidth = 2;
            ll.Params.Area.OutlineColor = TGIS_Color.FromRGB(100, 100, 100);
            ll.Params.Area.Color = TGIS_Color.FromRGB(180, 220, 180);
            GIS.Add(ll);

            var lv = new TGIS_LayerVector
            {
                Name = "select",
                CS = GIS.CS
            };
            GIS.Add(lv);

            //set full extent
            GIS.FullExtent();

            GIS.SelectionColor = System.Drawing.Color.Blue;
            GIS.SelectionTransparency = 30;
        }

        /// <summary>
        /// Draws the clicked points and, with two points, the selecting shape, then selects the counties it crosses.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="ptgs">the clicked points</param>
        /// <param name="pointsCount">the number of clicked points, 0-2</param>
        /// <param name="options">1 line, 2 circle, 3 rectangle</param>
        private static void DrawSelectedPoly(TGIS_ViewerWeb GIS, TGIS_Point[] ptgs, int pointsCount, int options)
        {

            TGIS_Shape pshp1 = null, pshp2 = null;

            TGIS_LayerVector lv = (TGIS_LayerVector)GIS.Get("select");
            lv.RevertAll();
            lv.Params.Marker.Size = -7;
            lv.Params.Marker.Color = TGIS_Color.Blue;
            lv.Params.Marker.OutlineWidth = 0;
            lv.Params.Marker.Style = TGIS_MarkerStyle.Circle;
            lv.Params.Line.Color = TGIS_Color.Blue;
            lv.Params.Line.Width = -3;
            lv.Params.Area.Pattern = TGIS_BrushStyle.Clear;
            lv.Params.Area.OutlineColor = TGIS_Color.Blue;
            lv.Params.Area.OutlineWidth = -3;

            if (pointsCount > 0)
            {
                TGIS_Point ptg1 = ptgs[0];
                pshp1 = lv.CreateShape(TGIS_ShapeType.Point);
                pshp1.Lock(TGIS_Lock.Extent);
                pshp1.AddPart();
                pshp1.AddPoint(ptg1);
                pshp1.Unlock();
            }

            if (pointsCount > 1)
            {
                TGIS_Point ptg2 = ptgs[1];
                pshp2 = lv.CreateShape(TGIS_ShapeType.Point);
                pshp2.Lock(TGIS_Lock.Extent);
                pshp2.AddPart();
                pshp2.AddPoint(ptg2);
                pshp2.Unlock();
            }

            GIS.SetParameters("CountiesTable", "[]");

            if (pointsCount == 2)
            {
                TGIS_Point ptg1 = ptgs[0];
                TGIS_Point ptg2 = ptgs[1];

                switch (options)
                {
                    case 1:
                        {
                            TGIS_Shape shp = lv.CreateShape(TGIS_ShapeType.Arc);
                            shp.Lock(TGIS_Lock.Extent);
                            shp.AddPart();
                            shp.AddPoint(ptg1);
                            shp.AddPoint(ptg2);
                            shp.Unlock();

                            SelectCounties(GIS, shp);
                        }; break;
                    case 2:
                        {
                            //create center point of circle
                            double radius = TGIS_Utils.GisPoint2Point(ptg1, ptg2);
                            TGIS_Topology tpl = new TGIS_Topology();
                            // 9 vertices in a quarter of the circle: 0 would give miter joins, a square around the point
                            TGIS_Shape shp = tpl.MakeBuffer(pshp1, radius, 9, true);
                            lv.AddShape(shp);

                            SelectCounties(GIS, shp);
                        }; break;
                    case 3:
                        {
                            TGIS_Shape shp = lv.CreateShape(TGIS_ShapeType.Polygon);

                            shp.Lock(TGIS_Lock.Extent);
                            shp.AddPart();
                            shp.AddPoint(TGIS_Utils.GisPoint(ptg1.X, ptg1.Y));
                            shp.AddPoint(TGIS_Utils.GisPoint(ptg2.X, ptg1.Y));
                            shp.AddPoint(TGIS_Utils.GisPoint(ptg2.X, ptg2.Y));
                            shp.AddPoint(TGIS_Utils.GisPoint(ptg1.X, ptg2.Y));
                            shp.AddPoint(TGIS_Utils.GisPoint(ptg1.X, ptg1.Y));
                            shp.Unlock();

                            SelectCounties(GIS, shp);
                        }; break;
                }
            }
        }

        /// <summary>
        /// Selects the counties that cross a shape and sends their names to the page.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="buf">the selecting shape</param>
        private static void SelectCounties(TGIS_ViewerWeb GIS, TGIS_Shape buf)
        {
            TGIS_LayerVector ll = (TGIS_LayerVector)GIS.Get("counties");

            //check all shapes
            var list = new List<string>();
            GIS.Lock();
            try
            {
                foreach (TGIS_Shape tmp in ll.Loop(buf.Extent, "", buf, TGIS_Utils.GIS_RELATE_INTERSECT(), true))
                {
                    tmp.IsSelected = true;
                    list.Add(tmp.GetField("name").ToString());
                }
            }
            finally
            {
                GIS.Unlock();
            }

            GIS.SetParameters("CountiesTable", JsonSerializer.Serialize(list));
        }
    }
}
