/* Topology sample - demonstrates combining two polygons, with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - two overlapping polygons, labeled "Shape A" and "Shape B"
     - buttons for union, intersection, difference A - B and B - A, and symmetrical difference (xor)
     - the result is put into an in-memory layer, each operation with its own color

   Key TatukGIS API concepts shown here:
     - TGIS_Topology.Combine: a new shape from two shapes
     - TGIS_TopologyCombineType: Union, Intersection, Difference, SymmetricalDifference
     - TGIS_Shape.MakeEditable, Params.Labels: a label for one shape
     - TGIS_LayerVector: an in-memory layer for the result
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.Topology
{
    /// <summary>
    /// Topology page: two polygons and the result of an operation on them.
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
        /// Prepares the viewer: the polygons are opened on Load.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Opens the polygons and adds the in-memory layer for the result.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Topology\topology.shp"));

            TGIS_LayerVector ll = (TGIS_LayerVector)GIS.Items[0];

            ll.Params.Area.OutlineColor = TGIS_Color.FromRGB(180, 180, 180);
            ll.Params.Area.Color = TGIS_Color.FromRGB(220, 220, 220);

            // set output layer
            var layerObj = new TGIS_LayerVector();
            layerObj.Name = "output";
            GIS.Add(layerObj);
            GIS.FullExtent();
        }

        /// <summary>
        /// Page handler of the operation buttons: combines the polygons and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="operation">A + B, A * B, A - B, B - A or A xor B</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetTopology(string gis_id, string operation)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                DoTopology(v, operation);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Combines the two polygons with an operation and puts the result into the result layer.
        /// </summary>
        /// <param name="gis">the viewer</param>
        /// <param name="operation">A + B (union), A * B (intersection), A - B, B - A (difference) or A xor B</param>
        private static void DoTopology(TGIS_ViewerWeb gis, string operation)
        {
            TGIS_Topology topologyObj = new TGIS_Topology();
            TGIS_TopologyCombineType combType = TGIS_TopologyCombineType.Union;
            bool dir = true;
            TGIS_LayerVector layerObj = (TGIS_LayerVector)gis.Items[1];
            TGIS_LayerVector ll = (TGIS_LayerVector)gis.Items[0];

            layerObj.RevertShapes();

            // set Topology parameters and result shape color
            switch (operation)
            {
                case "A + B":
                    combType = TGIS_TopologyCombineType.Union;
                    dir = true;
                    layerObj.Params.Area.Color = TGIS_Color.FromRGB(0x1b6ec2);
                    break;
                case "A * B":
                    layerObj.Params.Area.Color = TGIS_Color.FromRGB(0x6c757d);
                    dir = true;
                    combType = TGIS_TopologyCombineType.Intersection;
                    break;
                case "A - B":
                    layerObj.Params.Area.Color = TGIS_Color.FromRGB(0x17a2b8);
                    dir = true;
                    combType = TGIS_TopologyCombineType.Difference;
                    break;
                case "B - A":
                    layerObj.Params.Area.Color = TGIS_Color.FromRGB(0xdc3545);
                    dir = false;
                    combType = TGIS_TopologyCombineType.Difference;
                    break;
                case "A xor B":
                    layerObj.Params.Area.Color = TGIS_Color.FromRGB(0xffc107);
                    dir = true;
                    combType = TGIS_TopologyCombineType.SymmetricalDifference;
                    break;
            }

            TGIS_Shape shpA;
            TGIS_Shape shpB;

            // set shapes A and B
            if (dir)
            {
                shpA = ll.GetShape(1).MakeEditable();
                shpB = ll.GetShape(2).MakeEditable();

                shpA.Params.Labels.Value = "Shape A";
                shpB.Params.Labels.Value = "Shape B";
            }
            else
            {
                shpB = ll.GetShape(1).MakeEditable();
                shpA = ll.GetShape(2).MakeEditable();
                shpA.Params.Labels.Value = "Shape B";
                shpB.Params.Labels.Value = "Shape A";
            }

            // set labels
            shpA.Params.Labels.Color = TGIS_Color.FromRGB(255, 255, 255);
            shpA.Params.Labels.FontColor = TGIS_Color.FromRGB(80, 80, 80);

            shpB.Params.Labels.Color = TGIS_Color.FromRGB(255, 255, 255);
            shpB.Params.Labels.FontColor = TGIS_Color.FromRGB(80, 80, 80);

            // Combine shapes
            TGIS_Shape tmp = topologyObj.Combine(shpA, shpB, combType, false);
            if (tmp != null)
                layerObj.AddShape(tmp);
        }
    }
}
