/*
  MVC: a map in the view of a controller, as in an MVC application.

  What it shows:
   - AddControllersWithViews (Startup): views of controllers next to the Razor pages; the tag helpers of the
     library in a view (Views/_ViewImports.cshtml)
   - a controller that gets the service of the viewers (IGIS_Service) by dependency injection
   - an action that answers JSON: the cities whose name starts with the text the user types
   - an action for GIS.SendToHandler: it changes the viewer of the user inside UseViewerAsync and answers what
     the viewer sends to the page, so the page shows the map moved
*/

using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Controllers
{
    /// <summary>
    /// What the view of the map gets from the controller.
    /// </summary>
    public sealed class MvcMapViewModel
    {
        /// <summary>
        /// Project of the map, in the content root.
        /// </summary>
        public string Project { get; init; }

        /// <summary>
        /// Name of the layer of the cities.
        /// </summary>
        public string CityLayer { get; init; }
    }

    /// <summary>
    /// The controller of the MVC sample: the page of the map, the search of cities and the move to a city.
    /// </summary>
    [Route("Samples-Hosting/Mvc")]
    public class MvcMapController : Controller
    {
        private const string CITY_LAYER = "city1";
        private const string CITY_FIELD = "PPPTNAME";

        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The controller with the service of the viewers.
        /// </summary>
        /// <param name="gisService">the service of the viewers</param>
        public MvcMapController(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// The page of the map (Views/MvcMap/Index.cshtml).
        /// </summary>
        /// <returns>the view</returns>
        [HttpGet("")]
        public IActionResult Index()
        {
            return View(new MvcMapViewModel { Project = "~/App_Data/Poland/DCW/poland.ttkproject", CityLayer = CITY_LAYER });
        }

        /// <summary>
        /// The cities whose name starts with a text, for the list of the search box.
        /// </summary>
        /// <param name="id">id of the viewer of the page</param>
        /// <param name="prefix">the text typed</param>
        /// <returns>up to 15 names; NotFound when the server no longer has the viewer</returns>
        [HttpGet("Cities")]
        public async Task<IActionResult> Cities(string id, string prefix)
        {
            TGIS_ViewerWeb gis = _gisService.ViewerControl(id, false);
            if (gis == null)
                return NotFound();
            prefix = (prefix ?? "").Trim();
            if (prefix.Length == 0)
                return Json(Array.Empty<string>());

            // one request at a time works with a viewer: read its layer inside UseViewerAsync
            string[] names = await _gisService.UseViewerAsync(gis, v =>
            {
                var found = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                if (v.Get(CITY_LAYER) is TGIS_LayerVector lv)
                {
                    foreach (TGIS_Shape shp in lv.Loop())
                    {
                        string name = Convert.ToString(shp.GetField(CITY_FIELD))?.Trim();
                        if (!string.IsNullOrEmpty(name) && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                            found.Add(name);
                    }
                }
                return found.Take(15).ToArray();
            }, HttpContext);
            return Json(names);
        }

        /// <summary>
        /// Moves the map of the user to a city: the action of GIS.SendToHandler("/Samples-Hosting/Mvc/Locate").
        /// </summary>
        /// <param name="id">id of the viewer of the page</param>
        /// <param name="name">name of the city</param>
        /// <returns>the answer of the viewer, which the page shows; NotFound when the server no longer has the
        /// viewer (the page loads again)</returns>
        [HttpGet("Locate")]
        public async Task<IActionResult> Locate(string id, string name)
        {
            TGIS_ViewerWeb gis = _gisService.ViewerControl(id, false);
            if (gis == null)
                return NotFound();

            return new OkObjectResult(await _gisService.UseViewerAsync(gis, v =>
            {
                if ((v.Get(CITY_LAYER) is TGIS_LayerVector lv) && !string.IsNullOrWhiteSpace(name))
                {
                    foreach (TGIS_Shape shp in lv.Loop())
                    {
                        if (string.Equals(Convert.ToString(shp.GetField(CITY_FIELD))?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase) &&
                            !shp.IsEmpty)
                        {
                            if (v.Level < 8)
                                v.Level = 8;                           // close enough to see the city
                            v.Center = lv.Project(shp.GetPoint(0, 0)); // in the coordinate system of the map
                            v.SetParameters("City", Convert.ToString(shp.GetField(CITY_FIELD)).Trim());
                            break;
                        }
                    }
                }
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }
    }
}
