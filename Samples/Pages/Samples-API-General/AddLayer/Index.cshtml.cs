/* AddLayer sample - demonstrates building a map in code, without a project file, with TatukGIS Developer
   Kernel for ASP.NET Core.

   What the sample shows:
     - a layer of the countries of the world created as an object and given a gray fill
     - a layer of cities created from its file name, with a query that keeps only national capitals
     - orange circle markers and white labels with an outline, set in code (UseConfig = false ignores the
       settings file of the layer)

   Key TatukGIS API concepts shown here:
     - TGIS_LayerSHP: a shapefile layer; Path and Name set before it is added
     - TGIS_Utils.GisCreateLayer: creates the layer that fits a file
     - TGIS_ParamsVector: Area, Marker and Labels styles and the Query of a layer
     - TGIS_ViewerWeb.Add, FullExtent: add the layers and show all of them
*/

using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.AddLayer
{
    /// <summary>
    /// AddLayer page: a map of the world built in code from two shapefiles.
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
        /// Prepares the viewer: the layers are added on Load.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Adds the countries and the national capitals with their styles and shows the whole map.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Close();
            // add the world layer
            TGIS_LayerSHP ll = new TGIS_LayerSHP()
            {
                Path = GIS.MapContentRootPath(@"\App_Data\WorldDCW\world.shp"),
                Name = "country",
            };
            ll.Params.Area.Color = TGIS_Color.FromRGB(192, 192, 192);
            GIS.Add(ll);

            //add cities - national capitals
            ll = (TGIS_LayerSHP)TGIS_Utils.GisCreateLayer("cities", GIS.MapContentRootPath(@"\App_Data\WorldDCW\cities.shp"));
            ll.Params.Query = "STATUS='National capital'";
            ll.Params.Marker.Color = TGIS_Color.FromRGB(255, 128, 0);
            ll.Params.Marker.SmartSize = 16;
            ll.Params.Marker.Style = TGIS_MarkerStyle.Circle;
            ll.Params.Labels.Color = TGIS_Color.FromRGB(255, 255, 255);
            ll.Params.Labels.Field = "CITY_NAME";
            ll.Params.Labels.OutlineWidth = 2;
            ll.Params.Labels.SmartSize = 16;
            ll.UseConfig = false;
            GIS.Add(ll);

            //show layers in the viewer
            GIS.FullExtent();
        }
    }
}
