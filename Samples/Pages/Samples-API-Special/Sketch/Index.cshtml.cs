/* Sketch sample - demonstrates drawing on the map and GeoJSON layers of the browser, with TatukGIS Developer
   Kernel for ASP.NET Core.

   What the sample shows:
     - drawing points, lines, polygons, rectangles, circles, freehand lines and texts on the map, erasing them, undo
       and redo; the drawings as GeoJSON (longitude and latitude in WGS84), to download
     - a vector file of the user (GeoJSON, KML, GPX, GML, DXF, or a zip with a shapefile) read by the server and shown
       over the map as GeoJSON
     - the drawings and the file follow the map when its coordinate system changes: the browser projects them for
       WGS84 and Web Mercator, the server for other systems (here the Polish CS92, EPSG 2180)

   Key TatukGIS API concepts shown here:
     - TGIS_SketchTools: Tool, Style, Undo, Redo, Clear, Finish, ToGeoJSON, OnChange (JavaScript)
     - TGIS_LayerGeoJSON: Load, EPSG, Extent, styles from the properties of the features (JavaScript)
     - GisToGeoJSON: a file as GeoJSON by the server, api rest/convert/togeojson (JavaScript)
     - TGIS_ServiceOptions.UploadMaxBytes: turns that api on (Startup.cs)
     - the SetCSByEPSG command of the viewer
*/

using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.Sketch
{
    /// <summary>
    /// Sketch page: a map of Poland to draw on and to show files over.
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
        /// Opens the map of Poland.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Open(GIS.MapContentRootPath(@"\App_Data\Poland\DCW\poland.ttkgp"));
        }
    }
}
