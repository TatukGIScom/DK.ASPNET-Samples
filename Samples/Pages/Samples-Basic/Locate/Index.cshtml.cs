/* Locate sample - demonstrates finding the county under a click on a map of Wisconsin with TatukGIS Developer
   Kernel for ASP.NET Core.

   What the sample shows:
     - a click on the map finds the county under the mouse and zooms to it
     - the county is marked on the map with another style
     - the name, region and population of the county are shown on the page
     - a scale bar and a north arrow that follow the map

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.Click, Locate: the click event and the shape at a point of the map image
     - TGIS_ViewerWeb.FitScope, Zoom: zoom to the county and a bit out
     - TGIS_ViewerWeb.Field, SetParameters: read attributes of the shape and send them to the page
     - TGIS_ViewerWeb.PaintExtra, DrawScope: draw the found county again with another style
     - TGIS_ScaleWeb, TGIS_NorthArrowWeb: controls attached to the viewer with GIS_Viewer
*/

using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_Basic.Locate
{
    /// <summary>
    /// Locate page: a map of Wisconsin that shows the county under a click.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The uid of the found county, 0 when none.
        /// </summary>
        private long uid;
        /// <summary>
        /// The map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;
        /// <summary>
        /// The scale bar of the map.
        /// </summary>
        public TGIS_ScaleWeb GIS_Scale;
        /// <summary>
        /// The north arrow of the map.
        /// </summary>
        public TGIS_NorthArrowWeb GIS_NorthArrow;

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// Prepares the viewer, the scale bar and the north arrow.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");

            GIS.Clear();
            GIS.Load += GIS_Load;
            GIS.Click += GIS_Click;

            // called during drawing context
            GIS.PaintExtra += GIS_PaintExtra;
            uid = 0;

            GIS_Scale = _gisService.ScaleControl("GIS_Scale");
            GIS_Scale.Load += GISScale_Load;

            GIS_NorthArrow = _gisService.NorthArrowControl("GIS_NorthArrow");
            GIS_NorthArrow.Load += GISNarrow_Load;
        }

        /// <summary>
        /// Attaches the north arrow to the map viewer.
        /// </summary>
        /// <param name="sender">the north arrow</param>
        /// <param name="e">not used</param>
        private void GISNarrow_Load(object sender, EventArgs e)
        {
            TGIS_NorthArrowWeb narrow = (TGIS_NorthArrowWeb)sender;

            narrow.GIS_Viewer = GIS;
        }

        /// <summary>
        /// Attaches the scale bar to the map viewer.
        /// </summary>
        /// <param name="sender">the scale bar</param>
        /// <param name="e">not used</param>
        private void GISScale_Load(object sender, EventArgs e)
        {
            TGIS_ScaleWeb scale = (TGIS_ScaleWeb)sender;

            scale.GIS_Viewer = GIS;
        }


        /// <summary>
        /// Finds the county under the click, zooms to it and sends its attributes to the page.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">the point of the click in the map image</param>
        private void GIS_Click(object sender, ImageClickEventArgs e)
        {
            uid = GIS.Locate("counties", e.X, e.Y);

            if (uid != 0)
            {
                GIS.FitScope("counties", $"GIS_UID={uid}");
                GIS.Zoom *= 0.75;

                GIS.SetParameters("County", GIS.Field("counties", uid, "COUNTY"));
                GIS.SetParameters("Region", GIS.Field("counties", uid, "DNR_REGN"));
                GIS.SetParameters("Population", GIS.Field("counties", uid, "POPULATN"));
            }
        }

        /// <summary>
        /// Marks the found county on the map with the FlushS style of the project.
        /// </summary>
        /// <param name="_sender">the drawing context</param>
        /// <param name="_e">renderer of the map</param>
        private void GIS_PaintExtra(object _sender, TGIS_RendererEventArgs _e)
        {
            if (uid > 0)
                GIS.DrawScope("counties", $"GIS_UID = {uid}", "FlushS");
        }

        /// <summary>
        /// Opens the project.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\locateCounty.ttkgp"));
        }
    }
}
