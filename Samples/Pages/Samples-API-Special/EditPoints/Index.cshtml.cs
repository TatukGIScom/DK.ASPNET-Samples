/* EditPoints sample - demonstrates editing a shape by its coordinates in the browser, with TatukGIS Developer Kernel
   for ASP.NET Core.

   What the sample shows:
     - a table of the points of the shape that is edited: a value typed into the table moves the point on the map,
       a point moved with the mouse changes the table
     - the current point chosen in the table; a point inserted after it or the point deleted
     - the rectangle constraint: two clicks make a rectangle, a corner that is moved moves the corners next to it
     - the points as text: copied from the shape, or pasted and set as the points of the shape
     - the length and the area in meters while the shape is edited and while the mouse moves

   Key TatukGIS API concepts shown here:
     - TGIS_Editor.CreateEmptyShape, GetPoints, SetPoints, SetPoint, InsertPoint, DeletePoint (JavaScript)
     - TGIS_Editor.CurrentPoint, ActivePointIndex, SetConstraint, OnChange (JavaScript)
     - TGIS_ViewerWeb.OnMeasure, TGIS_Measure, VisibleExtent (JavaScript)
*/

using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Runtime.InteropServices;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.EditPoints
{
    /// <summary>
    /// EditPoints page: an aerial photo of Washington, D.C. in UTM zone 18N (meters) with a shape edited in the
    /// browser.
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
        /// Prepares the viewer: the map is opened on Load.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Load += GIS_Load;
        }

        /// <summary>
        /// Opens the aerial photo of Washington, D.C. (the pixel store directly on Windows, through ADO.NET on
        /// Linux).
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Washington\washington.ttkgp"));
            else
                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Washington\washington_adonet.ttkgp"));
        }
    }
}
