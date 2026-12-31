/* JoinAndRender sample - demonstrates joining a database table to a layer and coloring the shapes by its
   values, with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - the counties of California from the US Census TIGER data, with their names as labels
     - census statistics of the counties read from an SQLite database into a DataTable and joined to the
       shapes by the county code (the layer file has no statistics)
     - the counties colored in 10 zones from cyan to dark blue by the chosen field; no field: plain gray
     - a legend control with the zones
     - the field name from the page is checked against the list of the page before it goes into SQL

   Key TatukGIS API concepts shown here:
     - TGIS_LayerVector.JoinNET, JoinPrimary, JoinForeign: a .NET data table joined to the shapes
     - TGIS_ParamsRender: Expression, Zones, MinVal, MaxVal, StartColor, EndColor (colors by a field)
     - TGIS_Color.RenderColor: the area color taken from the render zones
     - TGIS_LegendWeb: the legend control attached to the viewer with GIS_Viewer
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.JoinAndRender
{
    /// <summary>
    /// JoinAndRender page: the counties of California colored by a census value, with a legend.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;
        /// <summary>
        /// The legend of the map.
        /// </summary>
        public TGIS_LegendWeb GIS_Legend;

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// Prepares the viewer and the legend.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            GIS_Legend = _gisService.LegendControl("GIS_Legend");
            GIS_Legend.Load += GISLegend_Load;
        }

        /// <summary>
        /// Attaches the legend to the map viewer.
        /// </summary>
        /// <param name="sender">the legend</param>
        /// <param name="e">not used</param>
        private void GISLegend_Load(object sender, EventArgs e)
        {
            TGIS_LegendWeb legend = (TGIS_LegendWeb)sender;

            legend.GIS_Viewer = GIS;
        }

        /// <summary>
        /// Adds the counties with white labels and shows the whole state.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            TGIS_LayerSHP ll = new TGIS_LayerSHP()
            {
                Path = GIS.MapContentRootPath(@"\App_Data\California\tl_2008_06_county.shp"),
                Name = "district",
                UseConfig = false
            };
            ll.Params.Labels.Field = "name";
            ll.Params.Labels.Pattern = TGIS_BrushStyle.Clear;
            ll.Params.Labels.OutlineWidth = 0;
            ll.Params.Labels.FontColor = TGIS_Color.FromRGB(255, 255, 255);
            ll.Params.Labels.Color = TGIS_Color.FromRGB(0, 0, 0);
            ll.Params.Labels.Position = TGIS_LabelPosition.MiddleCenter;
            ll.Params.Render.StartSize = 350;
            ll.Params.Render.EndSize = 1000;

            GIS.Add(ll);
            GIS.FullExtent();
        }

        /// <summary>
        /// Joins the statistics to the counties and colors them by a field, or removes the coloring.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="size">field of the statistics (from SIZE_FIELDS), empty for none</param>
        private static void UpdateRender(TGIS_ViewerWeb GIS, string size)
        {
            TGIS_LayerVector ll = (TGIS_LayerVector)GIS.Get("district");
            string vsize = size;

            if (string.IsNullOrEmpty(vsize))
            {
                ll.JoinNET = null;
                ll.Params.Render.Expression = "";
                ll.Params.Area.Color = TGIS_Color.LightGray;
                GIS.Draw();
                return;
            }

            // the statistics database, opened read only (the data is shared by all users) and closed after the queries
            var csb = new SqliteConnectionStringBuilder
            {
                DataSource = GIS.MapContentRootPath(@"\App_Data\California\Statistical\Stats.db").Replace('\\', Path.DirectorySeparatorChar),
                Mode = SqliteOpenMode.ReadOnly
            };
            double vmin, vmax;
            DataTable stats = new DataTable();
            using (var sqlConnection = new SqliteConnection(csb.ConnectionString))
            {
                sqlConnection.Open();

                // find min, max values for shapes; vsize is a field name from SIZE_FIELDS (the handler checked it),
                // never the text the browser sent
                using (var sqlCommand = new SqliteCommand($"SELECT min({vsize}) AS mini, max({vsize}) AS maxi FROM ce2000t", sqlConnection))
                using (SqliteDataReader dr = sqlCommand.ExecuteReader())
                {
                    dr.Read();
                    vmin = Convert.ToDouble(dr["mini"], CultureInfo.InvariantCulture);
                    vmax = Convert.ToDouble(dr["maxi"], CultureInfo.InvariantCulture);
                }

                // let's load data to a table
                using (var sqlCommand = new SqliteCommand("SELECT * FROM ce2000t ORDER BY fips", sqlConnection))
                using (SqliteDataReader dr = sqlCommand.ExecuteReader())
                    stats.Load(dr);
            }

            // connect layer with query results
            ll.JoinNET = stats;

            // set primary and foreign keys
            ll.JoinPrimary = "cntyidfp";
            ll.JoinForeign = "fips";

            ll.Params.Render.Expression = vsize;
            ll.Params.Render.Zones = 10;
            ll.Params.Render.MinVal = vmin;
            ll.Params.Render.MaxVal = vmax;
            ll.Params.Render.StartColor = TGIS_Color.FromRGB(0, 255, 255);
            ll.Params.Render.EndColor = TGIS_Color.FromRGB(0, 0, 200);
            ll.Params.Area.Color = TGIS_Color.RenderColor;
            ll.Params.Area.ShowLegend = true;

            GIS.Draw();
        }

        /// <summary>
        /// Fields of the ce2000t table that the list of the page offers: the only names put into the SQL query.
        /// </summary>
        private static readonly HashSet<string> SIZE_FIELDS = new HashSet<string>(StringComparer.Ordinal)
            { "pop2000", "male2000", "female2000", "under18", "asia", "black", "white", "hisp_lat" };

        /// <summary>
        /// Colors the districts by the chosen field, or removes the coloring when no field is chosen.
        /// </summary>
        /// <param name="gis_id">id of the viewer</param>
        /// <param name="size">field of the statistics, empty for none</param>
        /// <returns>the viewer answer; 400 for a field that is not in the list of the page, 404 for an unknown
        /// viewer</returns>
        public async Task<IActionResult> OnGetUpdateRender(string gis_id, string size)
        {
            // only the fields of the list: the field name goes into SQL and into the renderer
            if (!string.IsNullOrEmpty(size) && !SIZE_FIELDS.Contains(size))
                return BadRequest();

            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                if (string.IsNullOrEmpty(size))
                    UpdateRender(v, "");
                else
                    UpdateRender(v, size);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }
    }
}
