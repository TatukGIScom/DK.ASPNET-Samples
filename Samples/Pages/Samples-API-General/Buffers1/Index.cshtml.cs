/* Buffers1 sample - demonstrates buffers around a polygon, with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - a layer of polygons; a click on the map chooses the polygon the buffer is made for
     - buttons set the distance of the buffer from -20 to 20 km; a negative distance makes the buffer inside
       the polygon
     - the buffer is kept in an in-memory layer, half transparent over the polygons
     - the chosen polygon and the distance of each user are kept in the user's viewer (ViewState)

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.Locate: the shape near a map point of a click (precision in map units)
     - TGIS_Topology.MakeBuffer: the buffer polygon of a shape at a distance
     - TGIS_LayerVector: an in-memory layer for the result (RevertAll, AddShape)
     - TGIS_Shape.MakeEditable, Params: a style for one shape
     - TGIS_ViewerWeb.Paint: the buffer is made again on each paint from the kept values
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Drawing;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.Buffers1
{
    /// <summary>
    /// Buffers1 page: a layer of polygons with a buffer around the chosen polygon.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        // values written into the page; the state of each user's map is kept by its viewer (see KeptShapeId)
        /// <summary>
        /// The uid of the polygon chosen at the start, written into the page.
        /// </summary>
        public long ShapeId { get; set; } = 2;  // the shape signed at the start, without a buffer

        /// <summary>
        /// The buffer distance at the start (km), written into the page.
        /// </summary>
        public int BufferValue { get; set; }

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

        // the state of a user's map is kept in its viewer (ViewState): static fields would be shared by all users
        /// <summary>
        /// The uid of the polygon chosen by the user of a viewer.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the uid, 0 when none</returns>
        private static long KeptShapeId(TGIS_ViewerWeb _gis) => _gis.ViewState["ShapeId"] is long id ? id : 0;

        /// <summary>
        /// The buffer distance (km) chosen by the user of a viewer.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the distance, 0 when none</returns>
        private static int KeptBufferValue(TGIS_ViewerWeb _gis) => _gis.ViewState["BufferValue"] is int value ? value : 0;

        /// <summary>
        /// Page handler of the distance buttons: keeps the distance and the polygon and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="buffer">the distance in km, negative for a buffer inside</param>
        /// <param name="shapeUid">the uid of the chosen polygon</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetButtonClick(string gis_id, int buffer, int shapeUid)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                v.ViewState["BufferValue"] = buffer;
                v.ViewState["ShapeId"] = (long)shapeUid;
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Prepares the viewer with the values of the start.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.ViewState["ShapeId"] = ShapeId;
            GIS.ViewState["BufferValue"] = BufferValue;
            GIS.Load += GIS_Load;
            GIS.Click += GIS_Click;
            GIS.Paint += GIS_Paint;
        }

        /// <summary>
        /// Chooses the polygon under the click (5 pixels precision) and sends its uid to the page.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the point of the click</param>
        private void GIS_Click(object sender, ImageClickEventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            //let's locate a shape after click
            TGIS_Shape shp = (TGIS_Shape)GIS.Locate(e.MapPoint, 5 / GIS.Zoom);   //5 pixels precision

            //remember shapes uid
            if (shp != null)
            {
                GIS.ViewState["ShapeId"] = shp.Uid;
                GIS.SetParameters("ShapeId", shp.Uid.ToString());
            }
        }

        /// <summary>
        /// Opens the polygons and adds the in-memory layer for the buffer.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Topology\topology.shp"));
            //create a layer for buffer
            TGIS_LayerVector lb = new TGIS_LayerVector()
            {
                Name = "buffer",
                Transparency = 50
            };
            lb.Params.Area.Color = TGIS_Color.FromRGB(25, 50, 220);
            GIS.Add(lb);

            GIS.FullExtent();
        }

        /// <summary>
        /// Makes the buffer from the values kept by the viewer before the map is drawn.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the paint data</param>
        /// <param name="args">not used</param>
        private static void GIS_Paint(object sender, PaintEventArgs e, EventArgs args)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            CreateBuffer(GIS, KeptShapeId(GIS), KeptBufferValue(GIS));
        }

        /// <summary>
        /// Marks the chosen polygon and puts its buffer into the buffer layer.
        /// </summary>
        /// <param name="gis">the viewer</param>
        /// <param name="shapeId">the uid of the polygon, 0 for none</param>
        /// <param name="bufferValue">the distance in km</param>
        private static void CreateBuffer(TGIS_ViewerWeb gis, long shapeId, int bufferValue)
        {
            TGIS_LayerVector ll = (TGIS_LayerVector)gis.Items[0];
            ll.Params.Area.OutlineColor = TGIS_Color.FromRGB(180, 180, 180);
            ll.Params.Area.Color = TGIS_Color.FromRGB(220, 220, 220);

            TGIS_LayerVector lb = (TGIS_LayerVector)gis.Get("buffer");
            if (lb == null) return;
            lb.RevertAll();

            if (shapeId > 0)
            {
                TGIS_Shape shp = (TGIS_Shape)ll.GetShape(shapeId);
                if (shp == null) return;

                // mark the chosen shape
                shp = shp.MakeEditable();
                shp.Params.Area.Color = TGIS_Color.FromRGB(180, 180, 180);
                shp.Params.Area.OutlineColor = TGIS_Color.FromRGB(160, 160, 160);
                shp.Params.Area.OutlineWidth = -1;

                var tpl = new TGIS_Topology();

                TGIS_Shape tmp = tpl.MakeBuffer(shp, bufferValue * 1000, 9, false);
                if (tmp != null)
                {
                    lb.AddShape(tmp);
                }

                gis.Draw();
            };
        }
    }
}
