/* Buffers2 sample - demonstrates selecting shapes with a buffer, with TatukGIS Developer Kernel for
   ASP.NET Core.

   What the sample shows:
     - the counties of California; a buffer is made around Merced county
     - buttons set the size of the buffer; the counties the buffer crosses are selected
     - the names of the selected counties are sent to the page and listed under the map
     - the selection is drawn in blue, set once in the Init event of the viewer

   Key TatukGIS API concepts shown here:
     - TGIS_LayerVector.FindFirst: the first shape that matches an SQL expression
     - TGIS_Topology.MakeBuffer: the buffer polygon of a shape at a distance, with round corners
     - TGIS_LayerVector.Loop with GIS_RELATE_INTERSECT: the shapes that cross another shape
     - TGIS_Shape.IsSelected, TGIS_ViewerWeb.SelectionColor, SelectionTransparency: selection and its style
     - TGIS_ViewerWeb.SetParameters: sends the names (as JSON) to the page
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.Buffers2
{
    /// <summary>
    /// Buffers2 page: the counties of California selected by a buffer around Merced county.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;

        // the value written into the page; the buffer of each user's map is kept by its viewer (KeptBufferValue)
        /// <summary>
        /// The buffer size at the start, written into the page.
        /// </summary>
        public double BufferValue { get; set; }

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        // the state of a user's map is kept in its viewer (ViewState): a static field would be shared by all users
        /// <summary>
        /// The buffer size chosen by the user of a viewer.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the size, 0 when none</returns>
        private static double KeptBufferValue(TGIS_ViewerWeb _gis) => _gis.ViewState["BufferValue"] is double value ? value : 0;

        /// <summary>
        /// Page handler of the size buttons: keeps the size and answers with the new map and the selected counties.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="buffer">the size from the button (hundredths of the map units)</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetButtonClick(string gis_id, int buffer)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                v.ViewState["BufferValue"] = (double)buffer;
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Prepares the viewer without a buffer.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.ViewState["BufferValue"] = BufferValue; // no buffer at the start
            GIS.Init += GIS_Init;
            GIS.Load += GIS_Load;
            GIS.Paint += GIS_Paint;
        }

        /// <summary>
        /// Sets the color and the transparency of the selection.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Init(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.SelectionColor = System.Drawing.Color.Blue;
            GIS.SelectionTransparency = 20;
        }

        /// <summary>
        /// Opens the counties and adds the in-memory layer for the buffer.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\California\Counties.shp"));
            //create a layer for buffer
            TGIS_LayerVector lb = new TGIS_LayerVector()
            {
                Name = "buffer",
                Transparency = 70
            };
            lb.Params.Area.Color = TGIS_Color.FromRGB(255, 255, 0);
            GIS.Add(lb);

            GIS.FullExtent();
        }

        /// <summary>
        /// Makes the buffer from the kept size before the map is drawn and sends the names of the selected counties.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the paint data</param>
        /// <param name="args">not used</param>
        private static void GIS_Paint(object sender, PaintEventArgs e, EventArgs args)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            var res = CreateBuffer(GIS, KeptBufferValue(GIS));

            GIS.SetParameters("StatesList", JsonSerializer.Serialize(res));
        }

        /// <summary>
        /// Makes the buffer around Merced county and selects the counties it crosses.
        /// </summary>
        /// <param name="gis">the viewer</param>
        /// <param name="bufferValue">the size (hundredths of the map units)</param>
        /// <returns>the names of the selected counties</returns>
        private static List<string> CreateBuffer(TGIS_ViewerWeb gis, double bufferValue)
        {
            List<string> res = new List<string>();

            // the layer of the counties
            TGIS_LayerVector ll = (TGIS_LayerVector)gis.Get("counties");
            if (ll == null) return res;

            // the buffer around Merced county
            TGIS_LayerVector lb = (TGIS_LayerVector)gis.Get("buffer");
            if (lb == null) return res;


            TGIS_Shape shp = ll.FindFirst(TGIS_Utils.GisWholeWorld(), "NAME='Merced'", null, "", false);
            if (shp == null) return res;

            TGIS_Topology tpl = new TGIS_Topology();
            // round corners, 9 vertices in a quarter of a circle (0 would give miter joins)
            TGIS_Shape tmp = tpl.MakeBuffer(shp, bufferValue / 100, 9, false);

            TGIS_Shape buf;
            if (tmp != null)
            {
                lb.RevertAll();
                buf = lb.AddShape(tmp);
            }
            else buf = null;

            // the counties crossed by the buffer
            if (buf == null) return res;

            ll.IgnoreShapeParams = false;

            ll.DeselectAll();
            gis.Lock();
            //check all shapes
            foreach (TGIS_Shape stmp in ll.Loop(buf.Extent, "", buf, TGIS_Utils.GIS_RELATE_INTERSECT(), false))
            {
                tmp = stmp;
                tmp.IsSelected = true;
                res.Add(Convert.ToString(tmp.GetField("name")));
            };
            gis.Unlock();

            gis.Draw();
            return res;
        }
    }
}
