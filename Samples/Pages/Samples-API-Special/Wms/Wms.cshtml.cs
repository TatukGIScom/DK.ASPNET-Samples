/* Wms sample - demonstrates a WMS server, with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - the WMS service of the library (Startup: AddGisWms and MapGisWms) publishing the Poland project as WMS 1.3.0
       and 1.1.1: GetCapabilities, GetMap and GetFeatureInfo, at /tatukgis/wms/poland
     - this page answers WMS requests at an address of its own (older clients of the sample use it) by calling the
       service: TGIS_WmsService.AnswerAsync
     - a request without query parameters (a browser) goes to the description page (WmsAbout), which shows the map
       with OpenLayers and its feature info on a click

   Key TatukGIS API concepts shown here:
     - AddGisWms, TGIS_WmsOptions.AddMap, TGIS_WmsMap: the maps of the service, their coordinate systems and pools
     - TGIS_WmsService.AnswerAsync: the answer of a WMS request (capabilities, map, feature info or exception)
*/

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Threading.Tasks;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.Wms
{
    /// <summary>
    /// WMS sample: answers WMS requests of the Poland project at the address of this page with the WMS service of
    /// the library (map "poland" of Startup), as /tatukgis/wms/poland does.
    /// </summary>
    public class WMSModel : PageModel
    {
        /// <summary>
        /// Answers a WMS request. Without query parameters the request comes from a browser, not from a WMS client:
        /// it goes to the description page.
        /// </summary>
        /// <param name="wms">WMS service of the application (AddGisWms)</param>
        public async Task<IActionResult> OnGetAsync([FromServices] TGIS_WmsService wms)
        {
            if (Request.Query.Count == 0)
                return RedirectToPage("WmsAbout");

            TGIS_WmsAnswer answer;
            try
            {
                answer = await wms.AnswerAsync("poland", Request, HttpContext.RequestAborted);
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                return new EmptyResult(); // the client went away
            }

            // the answer is the handler's result: writing the response here and then rendering the page failed with
            // "Headers are read-only" and a cut answer
            if (answer.StatusCode == StatusCodes.Status503ServiceUnavailable)
                Response.Headers.RetryAfter = "5";
            Response.StatusCode = answer.StatusCode;
            return File(answer.Data, answer.ContentType);
        }
    }
}
