/* Wisconsin sample - demonstrates thematic maps of the counties of Wisconsin, with TatukGIS Developer Kernel
   for ASP.NET Core.

   What the sample shows:
     - four themes, each a project file with its own styles: forest areas and types, private forests in the
       Forest Tax Law program (NIPF), farms, and an analysis with five maps (population, milk cows, cows per
       person, NIPF acres in and not in the program)
     - a legend control that lists the layers of the map
     - a list of counties read from the SQLite database of the layers; a chosen county is zoomed to and marked
     - the choices of each user are kept in the user's viewer (ViewState), not in static fields
     - the county name from the browser is quoted before it goes into an SQL expression

   Key TatukGIS API concepts shown here:
     - TGIS_ViewerWeb.Open: opens a project file (.ttkgp) with the layers and their styles
     - TGIS_ViewerWeb.FitScope: zooms to the shapes that match an SQL expression (a scope)
     - TGIS_ViewerWeb.PaintExtra, DrawScope: draws the matching shapes again with another style
     - TGIS_ViewerWeb.ViewState: values of one user kept with the viewer
     - TGIS_LegendWeb: the legend control attached to the viewer with GIS_Viewer
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_Basic.Wisconsin
{
    /// <summary>
    /// Wisconsin page: thematic maps of the counties of Wisconsin with a legend and a list of counties.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The counties for the list of the page.
        /// </summary>
        public List<SelectListItem> Counties { get; set; }

        /// <summary>
        /// The county chosen in the list.
        /// </summary>
        public string SelectedCounty { get; set; }

        /// <summary>
        /// The maps of the Analysis theme for the list of the page.
        /// </summary>
        public List<SelectListItem> AnalysisList { get; set; }

        /// <summary>
        /// The analysis map chosen in the list.
        /// </summary>
        public string SelectedAnalysis { get; set; }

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

        // the theme, the analysis and the county a user chose: kept in the user's viewer (ViewState), static fields
        // would be shared by all users (a new visitor would reset the choice of everyone)
        /// <summary>
        /// The choices of one user: theme (1-4), analysis map (1-5) and county.
        /// </summary>
        private sealed class MapState
        {
            public int Theme = 1;
            public int Analysis = 1;
            public string County = "";
        }

        /// <summary>
        /// The choices of the user of a viewer, created on the first use.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the choices kept in the ViewState of the viewer</returns>
        private static MapState State(TGIS_ViewerWeb _gis)
        {
            if (_gis.ViewState["map"] is not MapState state)
                _gis.ViewState["map"] = state = new MapState();
            return state;
        }

        /// <summary>
        /// Page handler called by the theme buttons: opens the map of the theme and shows the chosen county again.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="theme">the theme, 1-4</param>
        /// <param name="analysis">the analysis map, 1-5 (used by theme 4)</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetUpdateMap(string gis_id, int theme, int analysis)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                MapState state = State(v);
                state.Theme = theme;
                state.Analysis = analysis;
                LoadTheme(v, theme, analysis);
                FitCounty(v, state); // the new map opens at its full extent: show the chosen county again

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Page handler called by the analysis list: opens the analysis map and shows the chosen county again.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="analysis">the analysis map, 1-5</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetUpdateAnalysis(string gis_id, int analysis)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                MapState state = State(v);
                state.Analysis = analysis;
                LoadTheme(v, state.Theme, state.Analysis);
                FitCounty(v, state);

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Page handler called by the county list: zooms to the county and marks it.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="name">name of the county</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetUpdateCounty(string gis_id, string name)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                MapState state = State(v);
                state.County = name ?? "";
                FitCounty(v, state);

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Fills the analysis list and prepares the viewer and the legend.
        /// </summary>
        public void OnGet()
        {
            Counties = new List<SelectListItem>();

            AnalysisList = new List<SelectListItem>();
            AnalysisList.Add(new SelectListItem() { Value = "1", Text = "Human Population of County" });
            AnalysisList.Add(new SelectListItem() { Value = "2", Text = "Milk Cows" });
            AnalysisList.Add(new SelectListItem() { Value = "3", Text = "Milk Cows / Person" });
            AnalysisList.Add(new SelectListItem() { Value = "4", Text = "NIPF acres in Forestry Tax Law Program" });
            AnalysisList.Add(new SelectListItem() { Value = "5", Text = "NIPF acres Not in Forestry Tax Law Program" });

            SelectedAnalysis = AnalysisList.FirstOrDefault<SelectListItem>().Text;

            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            // called during drawing context
            GIS.PaintExtra += GIS_PaintExtra;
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
        /// Opens the first theme and fills the list of counties.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            MapState state = State(GIS); // OnGet cleared the viewer: the first theme and analysis, no county
            LoadTheme(GIS, state.Theme, state.Analysis);
            PrepareCounties(GIS);
        }

        /// <summary>
        /// Zooms the map to the chosen county, once: when the county is chosen and when another map is opened. (It
        /// was done on every paint, so zoom and full extent no longer worked once a county was chosen.)
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <param name="_state">the choices of the user</param>
        private void FitCounty(TGIS_ViewerWeb _gis, MapState _state)
        {
            if (string.IsNullOrEmpty(_state.County))
                return;
            // the layer with the counties: "County names" in the first three maps, the analysis layer in the others
            _gis.FitScope(FindLayer(_state.Theme, _state.Analysis), "COUNTY = " + sqlText(_state.County));
        }

        /// <summary>
        /// A text value for a scope (an SQL WHERE expression): in quotes, each quote doubled. The county name comes
        /// from the browser: without this a quote in it would end the text and add the sender's own conditions.
        /// </summary>
        /// <param name="_value">text value</param>
        /// <returns>the quoted value</returns>
        private static string sqlText(string _value)
        {
            return "'" + (_value ?? "").Replace("'", "''") + "'";
        }

        /// <summary>
        /// Draws the counties of the analysis map again with its style and marks the chosen county (FlushC style).
        /// </summary>
        /// <param name="_sender">the drawing context</param>
        /// <param name="_e">renderer of the map</param>
        private void GIS_PaintExtra(object _sender, TGIS_RendererEventArgs _e)
        {
            // the sender is the drawing context: GIS is the viewer of the page that subscribed
            MapState state = State(GIS);
            var layer = FindLayer(state.Theme, state.Analysis);

            string qrel = ">=";
            string qval = "0";

            if (state.Theme == 4)
            {
                switch (state.Analysis)
                {
                    case 1:
                        GIS.DrawScope(layer, $"populatn {qrel} {qval}", "FlushP"); break;
                    case 2:
                        GIS.DrawScope(layer, $"MILK_COWS {qrel} {qval}", "FlushM"); break;
                    case 3:
                        GIS.DrawScope(layer, $"MILK_COWS/POPULATN {qrel} {qval}", "FlushM"); break;
                    case 4:
                        GIS.DrawScope(layer, $"TaxLawYes {qrel} {qval}", "FlushM"); break;
                    case 5:
                        GIS.DrawScope(layer, $"TaxLawNo {qrel} {qval}", "FlushM"); break;
                }
            }
            if (!string.IsNullOrEmpty(state.County))
                GIS.DrawScope(layer, "COUNTY = " + sqlText(state.County), "FlushC");
        }

        /// <summary>
        /// Opens the project of a theme or of an analysis map.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="theme">the theme, 1-4</param>
        /// <param name="analysis">the analysis map, 1-5 (used by theme 4)</param>
        private void LoadTheme(TGIS_ViewerWeb GIS, int theme, int analysis)
        {
            switch (theme)
            {
                case 1:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\ForestTypes.ttkgp")); break;
                case 2:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\NIPFinTax.ttkgp")); break;
                case 3:
                    GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\FarmsNum.ttkgp")); break;
                case 4:
                    {
                        switch (analysis)
                        {
                            case 1:
                                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\PeoplePpl.ttkgp")); break;
                            case 2:
                                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\MilkCows.ttkgp")); break;
                            case 3:
                                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\CowsPerson.ttkgp")); break;
                            case 4:
                                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\NIPF1.ttkgp")); break;
                            case 5:
                                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Wisconsin\NIPF2.ttkgp")); break;
                        }
                    }; break;
            }
        }

        /// <summary>
        /// Reads the names of the counties from the database of the layers for the list of the page.
        /// </summary>
        /// <param name="GIS">the viewer, for the path of the database</param>
        private void PrepareCounties(TGIS_ViewerWeb GIS)
        {
            SqliteConnection dbConnection = new SqliteConnection();
            dbConnection.ConnectionString = string.Format("Data Source={0}", GIS.MapContentRootPath(@"\App_Data\Wisconsin\wisconsin.db".Replace('\\', Path.DirectorySeparatorChar)));
            dbConnection.Open();

            var queryString = "SELECT DISTINCT [Wisconsin].[COUNTY] FROM [Wisconsin] WHERE [wisconsin].[COUNTY] > '' ORDER BY [wisconsin].[COUNTY]";

            SqliteCommand dbCommand = new SqliteCommand(queryString, dbConnection);

            using (SqliteDataReader rdr = dbCommand.ExecuteReader())
            {
                string val;
                while (rdr.Read())
                {
                    val = rdr[0].ToString();
                    Counties.Add(new SelectListItem() { Value = val, Text = val });
                }
            }
            dbConnection.Close();

            SelectedCounty = Counties.FirstOrDefault<SelectListItem>().Text;
        }

        /// <summary>
        /// The name of the layer with the counties in the map of a theme.
        /// </summary>
        /// <param name="theme">the theme, 1-4</param>
        /// <param name="analysis">the analysis map, 1-5 (used by theme 4)</param>
        /// <returns>the name of the layer</returns>
        private string FindLayer(int theme, int analysis)
        {
            string layer = "";

            switch (theme)
            {
                case 1:
                    layer = "County names"; break;
                case 2:
                    layer = "County names"; break;
                case 3:
                    layer = "County names"; break;
                case 4:
                    {
                        switch (analysis)
                        {
                            case 1:
                                layer = "Human Population"; break;

                            case 2:
                                layer = "Milk cows"; break;

                            case 3:
                                layer = "Cows per person"; break;
                            case 4:
                                layer = "NIPF area"; break;
                            case 5:
                                layer = "NIPF area"; break;

                        }
                    }; break;
            }
            return layer;
        }

    }
}
