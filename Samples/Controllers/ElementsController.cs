/*
  Elements: maps in an MVC view with the custom elements of the library, without tag helpers.

  What it shows:
   - AddGisElements (Startup): the maps that the pages may show, by name; a page never names a file
   - the elements tatukgis-viewer, tatukgis-legend, tatukgis-scale and tatukgis-north-arrow, defined by the module
     TatukGIS.NDK.ASPNET/DK_Blazor.min.js: an element asks the server for its viewer when it comes into the page
     and releases it when the page is left; the viewer belongs to the session of the user, as on a Razor page
   - an action that works with the viewer an element made: the id comes from element.viewer.Id
   The same elements work in a plain HTML page: wwwroot/Elements/Poland.html.
*/

using Microsoft.AspNetCore.Mvc;
using System.Linq;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Controllers
{
    /// <summary>
    /// The controller of the Elements sample: the page of the maps and the layers of a map of the user.
    /// </summary>
    [Route("Samples-Hosting/Elements")]
    public class ElementsController : Controller
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The controller with the service of the viewers.
        /// </summary>
        /// <param name="gisService">the service of the viewers</param>
        public ElementsController(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// The page of the maps (Views/Elements/Index.cshtml).
        /// </summary>
        /// <returns>the view</returns>
        [HttpGet("")]
        public IActionResult Index()
        {
            return View();
        }

        /// <summary>
        /// The layers of a map of the user, for the list of the page.
        /// </summary>
        /// <param name="id">id of the viewer (element.viewer.Id)</param>
        /// <returns>the names and whether each layer is shown; NotFound when the session of the user has no such
        /// viewer</returns>
        [HttpGet("Layers")]
        public async Task<IActionResult> Layers(string id)
        {
            TGIS_ViewerWeb gis = _gisService.ViewerControl(id, false);
            if (gis == null)
                return NotFound();

            // one request at a time works with a viewer: read it inside UseViewerAsync
            var layers = await _gisService.UseViewerAsync(gis, v =>
                v.Viewer.Items.Cast<TGIS_Layer>().Select(la => new { name = la.Caption, active = la.Active }).ToArray(),
                HttpContext);
            return Json(layers);
        }
    }
}
