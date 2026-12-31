/* Measure sample - demonstrates measuring a length and an area on the map, with TatukGIS Developer Kernel for
   ASP.NET Core.

   What the sample shows:
     - four click modes chosen on the page: zoom in, measure a distance, measure an area, zoom out
     - in the measure modes each click adds a point; the line or polygon is drawn in blue
     - the length (and for an area the perimeter and the area) is computed in the coordinate system of the map
       and written in metric units
     - the points of each user are kept between requests as WKT text in the user's viewer (ViewState)

   Key TatukGIS API concepts shown here:
     - TGIS_Shape.LengthCS, AreaCS: length and area on the ellipsoid of the coordinate system
     - TGIS_CSUnits.AsLinear, AsAreal: a value as text in the chosen units (TGIS_Utils.CSUnitsList)
     - TGIS_Utils.GisCreateShapeFromWKT, TGIS_Shape.ExportToWKT: a shape from WKT text and back
     - TGIS_ViewerWeb.CenterEx, ZoomIn, ZoomOut: zoom at the point of a click
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Drawing;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.Measure
{
    /// <summary>
    /// Measure page: a map of Poland with distance and area measuring.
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

        // the chosen option and the line or polygon a user draws: kept in the user's viewer (ViewState), static fields
        // would be shared by all users
        /// <summary>
        /// The click mode of one user (1 zoom in, 2 distance, 3 area, other zoom out), the line and the polygon as
        /// WKT, and the units.
        /// </summary>
        private sealed class MeasureState
        {
            public int Options = 1;
            public string WKTLine = "";
            public string WKTPoly = "";
            public TGIS_CSUnits Measure = TGIS_Utils.CSUnitsList.ByWKT("Metric");
        }

        /// <summary>
        /// The measuring state of the user of a viewer, created on the first use.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the state kept in the ViewState of the viewer</returns>
        private static MeasureState State(TGIS_ViewerWeb _gis)
        {
            if (_gis.ViewState["measure"] is not MeasureState state)
                _gis.ViewState["measure"] = state = new MeasureState();
            return state;
        }

        /// <summary>
        /// Prepares the viewer: the map is opened on Load, clicks are handled by GIS_Click, Paint draws the measure.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear(); // clears the ViewState as well: the page starts with Zoom
            GIS.Load += GIS_Load;
            GIS.Click += GIS_Click;
            GIS.Paint += GIS_Paint;
        }

        /// <summary>
        /// Page handler of the mode buttons: sets the click mode and removes the last measure.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="option">1 zoom in, 2 distance, 3 area, another value zoom out</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetOptionsClick(string gis_id, int option)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                MeasureState state = State(v);
                state.Options = option;
                state.WKTLine = "";
                state.WKTPoly = "";

                if (v.Get("measure") is TGIS_LayerVector lv)
                    lv.RevertShapes();

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Draws the measured line and polygon and sends their values to the page before the map is drawn.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the paint data</param>
        /// <param name="args">not used</param>
        private static void GIS_Paint(object sender, PaintEventArgs e, EventArgs args)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            MeasureState state = State(GIS);

            Draw_WKTLine(GIS, state.WKTLine, state.Measure);
            Draw_WKTPoly(GIS, state.WKTPoly, state.Measure);

            GIS.Draw();
        }

        /// <summary>
        /// Zooms or adds a point to the measure, by the click mode of the user.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the point of the click</param>
        private static void GIS_Click(object sender, ImageClickEventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            MeasureState state = State(GIS);

            switch (state.Options)
            {
                case 1:
                    {
                        GIS.CenterEx(e.X, e.Y);
                        GIS.ZoomIn();
                    }; break;
                case 2:
                    {
                        GIS_Distance(GIS, e, ref state.WKTLine);
                    }; break;
                case 3:
                    {
                        GIS_Area(GIS, e, ref state.WKTPoly);
                    }; break;
                default:
                    {
                        GIS.ZoomOut();
                    }; break;
            }
        }

        /// <summary>
        /// Opens the map of Poland and adds the in-memory layer for the measure.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\DCW\country.shp"));

            var lv = new TGIS_LayerVector();
            lv.Name = "measure";
            lv.CS = GIS.CS;
            GIS.Add(lv);
            lv.Params.Area.Pattern = TGIS_BrushStyle.Clear;
            lv.Params.Area.OutlineColor = TGIS_Color.Blue;
            lv.Params.Area.OutlineWidth = -3;
            lv.Params.Line.Color = TGIS_Color.Blue;
            lv.Params.Line.Width = -3;
            lv.Params.Marker.Size = -7;
            lv.Params.Marker.Color = TGIS_Color.Blue;
            lv.Params.Marker.OutlineWidth = 0;
            lv.Params.Marker.Style = TGIS_MarkerStyle.Circle;
        }

        /// <summary>
        /// Adds the point of a click to the measured line.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="e">the point of the click</param>
        /// <param name="wkt_line">the line as WKT, changed</param>
        private static void GIS_Distance(TGIS_ViewerWeb GIS, ImageClickEventArgs e, ref string wkt_line)
        {
            TGIS_LayerVector lv = (TGIS_LayerVector)GIS.Get("measure");

            TGIS_Shape shp;
            TGIS_Point ptg;

            if (!string.IsNullOrEmpty(wkt_line))
            {
                //create a line from WKT
                shp = TGIS_Utils.GisCreateShapeFromWKT(wkt_line);
                shp = lv.AddShape(shp);
            }
            else
            {
                //store starting point
                TGIS_Shape shp_pt = lv.CreateShape(TGIS_ShapeType.Point);
                shp_pt.Lock(TGIS_Lock.Extent);
                shp_pt.AddPart();
                ptg = GIS.ScreenToMap(new Point(e.X, e.Y));
                shp_pt.AddPoint(ptg);
                shp_pt.Unlock();

                //create shapes arc
                shp = lv.CreateShape(TGIS_ShapeType.Arc);
                shp.Lock(TGIS_Lock.Extent);
                shp.AddPart();
                shp.Unlock();
            }

            //add point to line
            ptg = GIS.ScreenToMap(new Point(e.X, e.Y));
            shp.Lock(TGIS_Lock.Extent);
            shp.AddPoint(ptg);
            shp.Unlock();

            //save a line as WKT
            wkt_line = shp.ExportToWKT();
        }

        /// <summary>
        /// Adds the point of a click to the measured polygon.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="e">the point of the click</param>
        /// <param name="wkt_poly">the polygon as WKT, changed</param>
        private static void GIS_Area(TGIS_ViewerWeb GIS, ImageClickEventArgs e, ref string wkt_poly)
        {

            TGIS_LayerVector lv = (TGIS_LayerVector)GIS.Get("measure");
            TGIS_Shape shp;
            TGIS_Point ptg;

            if (!string.IsNullOrEmpty(wkt_poly))
            {
                //Create a shape from WKT
                shp = TGIS_Utils.GisCreateShapeFromWKT(wkt_poly);
                shp = lv.AddShape(shp);
            }
            else
            {
                //store starting point
                TGIS_Shape shp_pt = lv.CreateShape(TGIS_ShapeType.Point);
                shp_pt.Lock(TGIS_Lock.Extent);
                shp_pt.AddPart();
                ptg = GIS.ScreenToMap(new Point(e.X, e.Y));
                shp_pt.AddPoint(ptg);
                shp_pt.Unlock();

                //create polygon
                shp = lv.CreateShape(TGIS_ShapeType.Polygon);
                shp.Lock(TGIS_Lock.Extent);
                shp.AddPart();
                shp.Unlock();
            }

            //add point to poly
            ptg = GIS.ScreenToMap(new Point(e.X, e.Y));
            shp.Lock(TGIS_Lock.Extent);
            shp.AddPoint(ptg);
            shp.Unlock();

            //save a poly as WKT
            wkt_poly = shp.ExportToWKT();
        }

        /// <summary>
        /// Draws the measured line and sends its length to the page.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="wkt_line">the line as WKT</param>
        /// <param name="measure">the units of the text</param>
        private static void Draw_WKTLine(TGIS_ViewerWeb GIS, string wkt_line, TGIS_CSUnits measure)
        {
            TGIS_LayerVector lv = (TGIS_LayerVector)GIS.Get("measure");

            if (!string.IsNullOrEmpty(wkt_line))
            {
                TGIS_Shape shp = TGIS_Utils.GisCreateShapeFromWKT(wkt_line);
                shp = lv.AddShape(shp);

                // draw it when its length is not 0
                if (shp.Length() > 0)
                {
                    GIS.SetParameters("Lbl_Distance", "Distance : " + measure.AsLinear(shp.LengthCS(), true));
                }
            }
            else
                GIS.SetParameters("Lbl_Distance", "");
        }

        /// <summary>
        /// Draws the measured polygon and sends its perimeter and area to the page.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="wkt_poly">the polygon as WKT</param>
        /// <param name="measure">the units of the text</param>
        private static void Draw_WKTPoly(TGIS_ViewerWeb GIS, string wkt_poly, TGIS_CSUnits measure)
        {
            TGIS_LayerVector lv = (TGIS_LayerVector)GIS.Get("measure");

            if (!string.IsNullOrEmpty(wkt_poly))
            {
                TGIS_Shape shp = TGIS_Utils.GisCreateShapeFromWKT(wkt_poly);
                shp = lv.AddShape(shp);

                // draw it when its length is not 0
                if (shp.Length() > 0)
                {
                    GIS.SetParameters("Lbl_Distance", "Distance : " + measure.AsLinear(shp.LengthCS(), true));
                    GIS.SetParameters("Lbl_Area", "Area : " + measure.AsAreal(shp.AreaCS(), true, "%s2"));
                }
            }
            else
            {
                GIS.SetParameters("Lbl_Area", "");

            }
        }

    }
}
