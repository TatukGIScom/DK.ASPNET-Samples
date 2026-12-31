/* REST Length sample - demonstrates a REST function that computes the length of a geometry, with TatukGIS
   Developer Kernel for ASP.NET Core.

   What the sample shows:
     - a GET request with a GeoJSON geometry and the EPSG code of its coordinate system
     - the answer in JSON: the length in meters (the perimeter of a polygon), or Status false with the error message
     - without query parameters the page describes the request and gives a sample link

   Key TatukGIS API concepts shown here:
     - TGIS_CSFactory.ByEPSG: a coordinate system from its EPSG code
     - TGIS_LayerVector with a CS: an in-memory layer, so the shape knows its coordinate system
     - TGIS_Shape.LengthCS: the length on the ellipsoid of the coordinate system
     - RestHelper (App_Code): parameters, GeoJSON and the JSON answer
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using TatukGIS.NDK;

namespace Samples.Pages.Samples_API_Special.Rest.Geometry.Length
{
    /// <summary>
    /// REST sample: answers the length (the perimeter for a polygon) of a GeoJSON geometry, in meters (LengthCS).
    /// Without query parameters the page shows the description of the request and a sample link.
    /// </summary>
    public class IndexModel : PageModel
    {
        /// <summary>
        /// The operation: reads and checks the parameters, computes the result; an exception becomes Status false
        /// and its message in the answer.
        /// </summary>
        private object DoRest(RestHelper _context)
        {
            if (_context.Method != "GET")
                throw new Exception("GET method required");

            int i_cs = _context.ParamAsInteger("CS");
            string s_geo = _context.ParamAsString("Geometry");

            TGIS_CSCoordinateSystem cs = TGIS_CSFactory.ByEPSG(i_cs);
            if (cs.EPSG == 0)
                throw new Exception("'CS' is unknown");

            JsonGeometry geo;
            try
            {
                geo = _context.FromJson<JsonGeometry>(s_geo);
            }
            catch (Exception ex_tmp)
            {
                throw new Exception("Bad 'geometry'. " + ex_tmp.Message);
            }

            if ((geo.Value == null) || (geo.Value.IsEmpty))
                throw new Exception("'Geometry' is null or empty");

            TGIS_LayerVector la = new TGIS_LayerVector();
            la.CS = cs;
            la.Open();
            TGIS_Shape shp_tmp = la.AddShape(geo.Value);
            double res = shp_tmp.LengthCS();

            return res;
        }

        /// <summary>
        /// With query parameters the request is the REST operation and gets the JSON answer; without them the
        /// page shows the description.
        /// </summary>
        public IActionResult OnGet()
        {
            if (Request.Query.Count == 0)
                return Page();

            // the answer is the handler's result: writing the response here and then rendering the page failed
            // with "Headers are read-only" and a cut answer
            return RestHelper.Answer(HttpContext, DoRest);
        }
    }
}
