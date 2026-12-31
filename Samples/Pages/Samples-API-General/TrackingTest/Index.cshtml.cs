/* TrackingTest sample - demonstrates moving objects on a map, with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - ten planes with random colors, directions and speeds over a map of Poland
     - the page asks the server every 2.5 seconds for a new map; on each paint the planes move one step
     - each plane is a point shape drawn with a CGM symbol turned to its direction, with its number as label
     - "Reset position" puts the planes at new random positions
     - the planes of each user are kept in the user's viewer (ViewState)

   Key TatukGIS API concepts shown here:
     - TGIS_LayerVector.RevertShapes, CreateShape, Lock, AddPart, AddPoint, Unlock: build the point shapes again
     - TGIS_Utils.SymbolList.Prepare: a symbol from a CGM file
     - TGIS_ParamsMarker.SymbolRotate: the angle of the symbol of one shape
     - TGIS_ViewerWeb.Paint: the planes move before the map is drawn
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.TrackingTest
{
    /// <summary>
    /// The position, direction, color and step of one plane.
    /// </summary>
    internal class PlanePosition
    {
        /// <summary>
        /// X of the plane in map units.
        /// </summary>
        public double X;
        /// <summary>
        /// Y of the plane in map units.
        /// </summary>
        public double Y;
        /// <summary>
        /// Direction of the plane in radians (the angle of its symbol).
        /// </summary>
        public double R;
        /// <summary>
        /// Color of the plane and of its label.
        /// </summary>
        public TGIS_Color C;
        /// <summary>
        /// Step of the plane along X on each paint.
        /// </summary>
        public double DX;
        /// <summary>
        /// Step of the plane along Y on each paint.
        /// </summary>
        public double DY;
    }

    /// <summary>
    /// TrackingTest page: planes that move over a map of Poland.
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

        // the planes of a user: kept in the user's viewer (ViewState), a static list would be shared by all users
        /// <summary>
        /// The planes of the user of a viewer, created on the first use.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the list kept in the ViewState of the viewer</returns>
        private static List<PlanePosition> Planes(TGIS_ViewerWeb _gis)
        {
            if (_gis.ViewState["planes"] is not List<PlanePosition> planes)
                _gis.ViewState["planes"] = planes = new List<PlanePosition>();
            return planes;
        }

        /// <summary>
        /// Prepares the viewer: the map and the planes are made on Load, the planes move on each Paint.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            GIS.Paint += GIS_Paint;
        }

        /// <summary>
        /// Moves each plane one step and builds its point shape again, then draws the map.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the paint data</param>
        /// <param name="args">not used</param>
        private void GIS_Paint(object sender, PaintEventArgs e, EventArgs args)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            TGIS_LayerVector lv = (TGIS_LayerVector)GIS.Items[1];
            lv.RevertShapes();

            List<PlanePosition> objTable = Planes(GIS);
            for (int i = 0; i < objTable.Count; i++)
            {
                TGIS_Shape shp = lv.CreateShape(TGIS_ShapeType.Point);
                shp.Lock(TGIS_Lock.Extent);
                shp.SetField("Name", Convert.ToString(i + 1));
                shp.Params.Marker.SymbolRotate = objTable[i].R;
                shp.Params.Marker.Color = TGIS_Color.FromRGB(objTable[i].C.ARGB);
                shp.Params.Labels.FontColor = TGIS_Color.FromRGB(objTable[i].C.ARGB);
                shp.Params.Labels.Color = TGIS_Color.White;
                objTable[i].X = objTable[i].X + objTable[i].DX;
                objTable[i].Y = objTable[i].Y + objTable[i].DY;
                shp.AddPart();
                shp.AddPoint(TGIS_Utils.GisPoint(objTable[i].X, objTable[i].Y));
                shp.Unlock();
            }
            GIS.Draw();
        }

        /// <summary>
        /// Opens the map of Poland and adds the layer of the planes with their symbol and labels.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\DCW\country.shp"));

            var ll = new TGIS_LayerVector();
            ll.Params.Marker.Symbol = TGIS_Utils.SymbolList.Prepare(GIS.MapContentRootPath(@"\App_Data\Symbols\2267.cgm"));
            ll.Params.Marker.SymbolRotate = Math.PI / 2;
            ll.Params.Marker.Size = -20;
            GIS.Add(ll);
            ll.AddField("Name", TGIS_FieldType.String, 255, 0);
            ll.Params.Labels.Field = "Name";

            SetStartPosition(GIS);
        }

        /// <summary>
        /// Puts ten planes at random positions with random colors, directions and speeds.
        /// </summary>
        /// <param name="gis">the viewer</param>
        private static void SetStartPosition(TGIS_ViewerWeb gis)
        {
            Random rnd = new Random();
            // the start values of the planes
            List<PlanePosition> objTable = Planes(gis);
            objTable.Clear();
            TGIS_Extent ext = gis.Extent;

            for (int i = 0; i < 10; i++)
            {
                var pos = new PlanePosition();

                //set initial position 

                pos.X = ext.XMin + (ext.XMax - ext.XMin) * rnd.NextDouble();
                pos.Y = ext.YMin + (ext.YMax - ext.YMin) * rnd.NextDouble();

                // set object color 
                pos.C = TGIS_Color.FromRGB((byte)rnd.Next(255), (byte)rnd.Next(255), (byte)rnd.Next(255));

                // set angle 
                var angle = rnd.NextDouble() * 2 * Math.PI;
                pos.R = angle;

                // some pseudo speed 
                var speed = (ext.YMax - ext.YMin) * (rnd.NextDouble()) / 20;

                // set dx and dy as a function of angle and speed 
                pos.DX = speed * Math.Sin(angle);
                pos.DY = speed * Math.Cos(angle);

                objTable.Add(pos);
            }
            gis.FullExtent();
        }

        /// <summary>
        /// Page handler called by the timer of the page: draws the map, so the planes move.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetRefresh(string gis_id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Page handler of the Reset position button: puts the planes at new random positions.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetReset(string gis_id)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                SetStartPosition(v);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

    }
}
