/* Triangulation sample - demonstrates Voronoi and Delaunay layers made from points, with TatukGIS Developer
   Kernel for ASP.NET Core.

   What the sample shows:
     - the populated places of Florida from the Digital Chart of the World as yellow points
     - a Voronoi diagram (an area around each point) or a Delaunay triangulation (triangles between the points),
       chosen on the page
     - the areas or triangles colored by their size, from white to red (Voronoi) or blue (Delaunay)
     - on Windows the points read the SQLite file directly, on Linux through ADO.NET (a second layer file)

   Key TatukGIS API concepts shown here:
     - TGIS_LayerVoronoi, TGIS_LayerDelaunay: layers that build their shapes from the points of another layer
     - TGIS_LayerVector.ImportLayer: copies the shapes of a layer
     - TGIS_ParamsRender: colors by an expression (GIS_AREA) in zones between two colors
     - TGIS_LayerVector.ParamsList: the styles of a layer
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.Triangulation
{
    /// <summary>
    /// Triangulation page: points of Florida with a Voronoi or Delaunay layer.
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
        /// Page handler called by the choice: builds the chosen layer and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="name">Voronoi or Delaunay</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetTriangulation(string gis_id, string name)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                DoTriangulation(v, name);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Removes the old result layer and builds a Voronoi or Delaunay layer from the points.
        /// </summary>
        /// <param name="gis">the viewer</param>
        /// <param name="name">Voronoi or Delaunay; another value only removes the old layer</param>
        private static void DoTriangulation(TGIS_ViewerWeb gis, string name)
        {
            if (gis.Get("Voronoi") != null)
                gis.Delete("Voronoi");
            if (gis.Get("Delaunay") != null)
                gis.Delete("Delaunay");

            if (name == "Voronoi")
            {
                TGIS_LayerVector lv = new TGIS_LayerVoronoi();
                lv.Name = "Voronoi";
                lv.ImportLayer((TGIS_LayerVector)gis.Items[0], gis.Extent, TGIS_ShapeType.Unknown, "", false);
                lv.Transparency = 60;

                lv.Params.Render.Expression = "GIS_AREA";
                lv.Params.Render.MinVal = 10000000;
                lv.Params.Render.MaxVal = 1300000000;
                lv.Params.Render.StartColor = TGIS_Color.White;
                lv.Params.Render.EndColor = TGIS_Color.Red;
                lv.Params.Render.Zones = 10;
                lv.Params.Area.Color = TGIS_Color.RenderColor;
                lv.CS = gis.CS;

                gis.Add(lv);
                gis.InvalidateWholeMap();
            }
            else if (name == "Delaunay")
            {
                TGIS_LayerVector lv = new TGIS_LayerDelaunay();
                lv.Name = "Delaunay";
                lv.ImportLayer((TGIS_LayerVector)gis.Items[0], gis.Extent, TGIS_ShapeType.Unknown, "", false);
                lv.Transparency = 60;

                lv.Params.Render.Expression = "GIS_AREA";
                lv.Params.Render.MinVal = 10000000;
                lv.Params.Render.MaxVal = 1300000000;
                lv.Params.Render.StartColor = TGIS_Color.White;
                lv.Params.Render.EndColor = TGIS_Color.Blue;
                lv.Params.Render.Zones = 10;
                lv.Params.Area.Color = TGIS_Color.RenderColor;
                lv.CS = gis.CS;

                gis.Add(lv);
                gis.InvalidateWholeMap();
            }
        }

        /// <summary>
        /// Prepares the viewer: the points are opened on Load.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Opens the points (directly on Windows, through ADO.NET on Linux), sets their style and builds the Voronoi layer.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Florida-DCW\1pppoint.ttkls"));
            else
                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Florida-DCW\1pppoint_adonet.ttkls"));

            // the style of the points (yellow circles) and a second style "selected"
            TGIS_LayerVector lv = (TGIS_LayerVector)GIS.Items[0];
            lv.ParamsList.ClearAndSetDefaults();
            lv.Params.Marker.Color = TGIS_Color.Yellow;
            lv.Params.Marker.OutlineWidth = 2;
            lv.Params.Marker.Style = TGIS_MarkerStyle.Circle;

            lv.ParamsList.Add();
            lv.Params.Style = "selected";
            lv.Params.Area.OutlineWidth = 1;
            lv.Params.Area.Color = TGIS_Color.Blue;
            GIS.FullExtent();

            DoTriangulation(GIS, "Voronoi");
        }
    }
}
