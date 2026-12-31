/* DCW sample - demonstrates finding a city on a map of Florida from the Digital Chart of the World with
   TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - a project with many layers of the Digital Chart of the World (roads, rivers, cities, land use)
     - the list of cities read from the SQLite database of the layers with an ordinary SQL query
     - a click on a city in the list moves the map to it and marks it with a different style
     - on Windows the layers read the SQLite file directly (Sqlite=), on Linux through ADO.NET with
       Microsoft.Data.Sqlite (a second project file, *_adonet.ttkls layers)
     - the chosen city of each user is kept in the user's viewer (ViewState), not in a static field

   Key TatukGIS API concepts shown here:
     - IGIS_Service.ViewerControl, UseViewerAsync: the viewer of the user and one request at a time with it
     - TGIS_ViewerWeb.FitScope: zooms to the shapes that match an SQL expression (a scope)
     - TGIS_ViewerWeb.PaintExtra, DrawScope: draws the matching shapes again with another style
     - TGIS_ViewerWeb.PreRender, PostResponse: draws the map and answers a page handler
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_Basic.DCW
{
    /// <summary>
    /// DCW page: a map of Florida with a list of its cities.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The cities for the list of the page.
        /// </summary>
        public List<SelectListItem> Cities { get; set; }

        /// <summary>
        /// The city shown on the map.
        /// </summary>
        public string SelectedCity { get; set; }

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
        /// Page handler called by the city list: moves the map to the city and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="name">name of the city</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetUpdateCity(string gis_id, string name)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                SelectedCity = name;

                FindCity(v, name);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Moves the map to a city and keeps the city to mark it on the map.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="name">name of the city</param>
        private void FindCity(TGIS_ViewerWeb GIS, string name)
        {
            // the city of a user: kept in the user's viewer (ViewState), a static field would be shared by all users
            GIS.ViewState["city"] = name;
            var oldZoom = GIS.Zoom;
            GIS.FitScope("cities", "PPPTNAME = " + sqlText(name));
            GIS.Zoom = oldZoom;
            if (GIS.Zoom < 200)
                GIS.Zoom = 200;
        }

        /// <summary>
        /// Prepares the viewer: the map is opened on Load and the chosen city is marked on each paint.
        /// </summary>
        public void OnGet()
        {
            Cities = new List<SelectListItem>();

            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;

            // called during drawing context
            GIS.PaintExtra += GIS_PaintExtra;
        }

        /// <summary>
        /// Marks the chosen city on the map with the FlushCt style of the project.
        /// </summary>
        /// <param name="_sender">the drawing context</param>
        /// <param name="_e">renderer of the map</param>
        private void GIS_PaintExtra(object _sender, TGIS_RendererEventArgs _e)
        {
            // the sender is the drawing context: GIS is the viewer of the page that subscribed
            string city = GIS.ViewState["city"] as string;
            if (!string.IsNullOrEmpty(city))
                GIS.DrawScope("cities", "PPPTNAME = " + sqlText(city), "FlushCt");
        }

        /// <summary>
        /// A text value for a scope (an SQL WHERE expression): in quotes, each quote doubled. The city name comes
        /// from the browser: without this a quote in it would end the text and add the sender's own SQL.
        /// </summary>
        /// <param name="_value">text value</param>
        /// <returns>the quoted value</returns>
        private static string sqlText(string _value)
        {
            return "'" + (_value ?? "").Replace("'", "''") + "'";
        }

        /// <summary>
        /// Reads the names of the cities from the database of the layers for the list of the page.
        /// </summary>
        /// <param name="GIS">the viewer, for the path of the database</param>
        private void prepareCities(TGIS_ViewerWeb GIS)
        {
            SqliteConnection dbConnection = new SqliteConnection();
            dbConnection.ConnectionString = string.Format("Data Source={0}", GIS.MapContentRootPath(@"\App_Data\Florida-DCW\dcw_data.db".Replace('\\', Path.DirectorySeparatorChar)));
            dbConnection.Open();

            var queryString = "SELECT DISTINCT [dcw1pppoint_FEA].[PPPTNAME] FROM [dcw1pppoint_FEA] WHERE [dcw1pppoint_FEA].[PPPTNAME] > '' ORDER BY [dcw1pppoint_FEA].[PPPTNAME]";

            SqliteCommand dbCommand = new SqliteCommand(queryString, dbConnection);

            using (SqliteDataReader rdr = dbCommand.ExecuteReader())
            {
                string val;
                while (rdr.Read())
                {
                    val = rdr[0].ToString();
                    Cities.Add(new SelectListItem() { Value = val, Text = val });
                }
            }
            dbConnection.Close();

            SelectedCity = Cities.FirstOrDefault<SelectListItem>().Text;
        }

        /// <summary>
        /// Opens the project (SQLite file directly on Windows, ADO.NET on Linux), fills the list of cities and shows the first city.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            GIS.Lock();
            try
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data\Florida-DCW\florida.ttkgp"));
                else
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data\Florida-DCW\florida_adonet.ttkgp"));

                prepareCities(GIS);

                FindCity(GIS, SelectedCity);
            }
            finally
            {
                GIS.Unlock();
            }
        }
    }
}
