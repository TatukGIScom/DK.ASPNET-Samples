/* Aggregation sample - demonstrates dynamic aggregation of many points into groups, with TatukGIS Developer
   Kernel for ASP.NET Core.

   What the sample shows:
     - a layer with many cities; at a small scale their markers cover each other
     - a list of the aggregation methods of the kernel (and "Off"): a method joins near points into one
       marker with the number of points, and the groups change with the scale
     - the list is filled from the factory, so new methods of the kernel show up without a code change

   Key TatukGIS API concepts shown here:
     - TGIS_LayerVector.DynamicAggregator: the aggregation of a point layer, null for none
     - TGIS_DynamicAggregatorFactory.Names, CreateInstance: the methods and an object of one of them
     - TGIS_ViewerWeb.InvalidateWholeMap, Update: draw the whole map again
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.Aggregation
{
    /// <summary>
    /// Aggregation page: a map of cities with a list of aggregation methods.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The aggregation methods for the list of the page, "Off" first.
        /// </summary>
        public List<SelectListItem> Methods { get; set; }

        /// <summary>
        /// The method chosen in the list.
        /// </summary>
        public string SelectedMethod { get; set; }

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
        /// Sets the aggregation of the cities layer and draws the map again.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="name">name of a method from the factory, or "Off"</param>
        public void UpdateAggregator(TGIS_ViewerWeb GIS, string name)
        {
            if (GIS.IsEmpty) return;

            TGIS_LayerVector lv = (TGIS_LayerVector)GIS.Get("cities");
            lv.Transparency = 70;

            if (name == "Off")
                lv.DynamicAggregator = null;
            else
                lv.DynamicAggregator = TGIS_DynamicAggregatorFactory.CreateInstance(name, lv);

            GIS.InvalidateWholeMap();
            GIS.Update();
        }

        /// <summary>
        /// Page handler called by the list: sets the chosen method and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="name">name of the method, or "Off"</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetUpdateAggregator(string gis_id, string name)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                UpdateAggregator(v, name);
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Prepares the viewer; on Load it opens the project and fills the list of methods.
        /// </summary>
        public void OnGet()
        {
            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += (g, e) =>
            {
                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Aggregation\Aggregation.ttkproject"));

                List<string> methods = new List<string>();
                methods.Clear();
                methods.Add("Off");

                for (int i = 0; i < TGIS_DynamicAggregatorFactory.Names.Count; i++)
                {
                    methods.Add(TGIS_DynamicAggregatorFactory.Names[i]);
                };
                Methods = methods.Select(x => new SelectListItem() { Value = x, Text = x }).ToList();
            };
            SelectedMethod = "Off";
        }
    }
}
