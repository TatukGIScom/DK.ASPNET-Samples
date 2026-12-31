/* JoinAndChart sample - demonstrates joining a database table to a layer and drawing charts from it, with
   TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - the counties of California from the US Census TIGER data, with their names as labels
     - census statistics of the counties read from an SQLite database into a DataTable and joined to the
       shapes by the county code (the layer file has no statistics)
     - a pie or bar chart on each county with the chosen pair of values, sized by a chosen field
     - the chart legend of the layer
     - the names from the page are checked against the lists of the page before they go into SQL

   Key TatukGIS API concepts shown here:
     - TGIS_LayerVector.JoinNET, JoinPrimary, JoinForeign: a .NET data table joined to the shapes
     - TGIS_ParamsChart: Style (Pie or Bar), Size, Legend, ShowLegend
     - TGIS_ParamsRender: Expression, Zones, MinVal, MaxVal, StartSize, EndSize, Chart (sizes by a field)
     - TGIS_Utils.GIS_RENDER_SIZE: a size taken from the render zones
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

namespace Samples.Pages.Samples_API_General.JoinAndChart
{
    /// <summary>
    /// JoinAndChart page: the counties of California with charts of census values.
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
        /// Prepares the viewer: the counties are added on Load.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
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
                Name = "tl_2008_06_county",
                UseConfig = false
            };
            ll.Params.Labels.Field = "name";
            ll.Params.Labels.Pattern = TGIS_BrushStyle.Clear;
            ll.Params.Labels.OutlineWidth = 0;
            ll.Params.Labels.FontColor = TGIS_Color.FromRGB(255, 255, 255);
            ll.Params.Labels.Color = TGIS_Color.FromRGB(0, 0, 0);
            ll.Params.Labels.Position = TGIS_LabelPosition.MiddleCenter | TGIS_LabelPosition.Flow;
            
            GIS.Add(ll);
            GIS.FullExtent();
        }

        /// <summary>
        /// Joins the statistics to the counties and sets the charts.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="size">field that sizes the charts (from SIZE_FIELDS)</param>
        /// <param name="value">fields shown in the charts, separated by a colon (from VALUE_FIELDS)</param>
        /// <param name="style">Pie or Bar</param>
        private static void UpdateChart(TGIS_ViewerWeb GIS, string size, string value, string style)
        {
            TGIS_LayerVector ll = (TGIS_LayerVector)GIS.Get("tl_2008_06_county");
            string vsize = size;
            string vvalues = value;
            string vstyle = style;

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

            // Set the chart style: "Pie" or "Bar"
            ll.Params.Chart.Style = TGIS_Utils.ParamChart(vstyle, TGIS_ChartStyle.Pie);
            
            // The chart size will be set by Render in the range of 350 to 1000
            // depending on the value of the "vsize" field
            ll.Params.Chart.Size = TGIS_Utils.GIS_RENDER_SIZE();
            ll.Params.Render.StartSize = 350;
            ll.Params.Render.EndSize = 1000;
            ll.Params.Render.Expression = vsize;

            // The Renderer will create 10 zones to group field values,
            // starting from "vmin" and ending with "vmax"
            ll.Params.Render.Zones = 10;
            ll.Params.Render.MinVal = vmin;
            ll.Params.Render.MaxVal = vmax;
  
            // For 'Bar' chart you can replace '0:0' by 'min:max' to set custom Y-axis limits.
            // 'vvalues' contains list of values displayed on the chart.
            // In this sample field names are used, e.g. 'male2000:female2000'.
            // Values need to be divided by a colon ':'.
            ll.Params.Render.Chart = "0:0:" + vvalues;

            // If necessary, the chart can also be included in the legend
            ll.Params.Chart.Legend = ll.Params.Render.Chart;
            ll.Params.Chart.ShowLegend = true;
  
            GIS.Draw();
        }

        /// <summary>
        /// Fields of the ce2000t table that the size list offers: the only names put into the SQL query.
        /// </summary>
        private static readonly HashSet<string> SIZE_FIELDS = new HashSet<string>(StringComparer.Ordinal)
            { "pop2000", "male2000", "female2000", "under18", "asia", "black", "white", "hisp_lat" };

        /// <summary>
        /// Field pairs that the values list offers for the charts.
        /// </summary>
        private static readonly HashSet<string> VALUE_FIELDS = new HashSet<string>(StringComparer.Ordinal)
            { "black:white", "pop2000:square_mil", "male2000:female2000" };

        /// <summary>
        /// Chart styles of the style list.
        /// </summary>
        private static readonly HashSet<string> CHART_STYLES = new HashSet<string>(StringComparer.Ordinal)
            { "Pie", "Bar" };

        /// <summary>
        /// Draws the charts for the size field, the value fields and the style chosen on the page.
        /// </summary>
        /// <param name="gis_id">id of the viewer</param>
        /// <param name="size">field that sizes the charts</param>
        /// <param name="value">fields shown in the charts, separated by a colon</param>
        /// <param name="style">Pie or Bar</param>
        /// <returns>the viewer answer; 400 for a value that is not in the lists of the page, 404 for an unknown
        /// viewer</returns>
        public async Task<IActionResult> OnGetUpdateChart(string gis_id, string size, string value, string style)
        {
            // only the values of the lists: the field names go into SQL and into the renderer
            if (!SIZE_FIELDS.Contains(size ?? "") || !VALUE_FIELDS.Contains(value ?? "") || !CHART_STYLES.Contains(style ?? ""))
                return BadRequest();

            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                UpdateChart(v, size, value, style);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }
    }
}
