/* REST helper of the samples - answers a REST request of a Razor page with JSON.

   The REST samples (Samples-API-Special/Rest/Geometry/Area, Length, Project) are Razor pages: without query
   parameters a page shows its description, with them it is the REST operation and answers
   { "Status": true|false, "Result": ..., "Message": "..." }.

   What the helper shows:
     - returning the JSON answer as the page handler's result (IActionResult), so nothing writes the response
       before the page result runs
     - reading query parameters with the invariant culture, a missing parameter reported in the answer
     - turning GeoJSON into a TGIS_Shape and back (JsonGeometry) with Newtonsoft.Json

   The library itself offers the same operations at api/tatukgis/rest/areaCS, rest/lengthCS and
   rest/project/geometry (GisController).
*/

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using TatukGIS.NDK;

namespace Samples
{
    /// <summary>
    /// Converts a JsonGeometry from and to GeoJSON: reading creates the shape with GisCreateShapeFromJSON, writing
    /// exports the shape with ExportToJSON (null for no shape).
    /// </summary>
    class JsonGeometryConverter : JsonConverter
    {
        /// <summary>
        /// Writes the shape of a JsonGeometry as GeoJSON, or null when there is no shape.
        /// </summary>
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            String tmp;
            TGIS_Shape shp = ((JsonGeometry)(value)).Value;

            if (shp == null)
            {
                tmp = "null";
            }
            else
            {
                tmp = shp.ExportToJSON();
            }
            writer.WriteRawValue(tmp);
        }

        /// <summary>
        /// Reads a GeoJSON geometry object into a JsonGeometry (no shape for a JSON null).
        /// </summary>
        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            JsonGeometry geo;
            TGIS_Shape shp = null;
            if (reader.TokenType != JsonToken.Null)
            {
                JObject wrapper = JObject.Load(reader);
                String tmp = wrapper.ToString(Formatting.None);

                shp = TGIS_Utils.GisCreateShapeFromJSON(tmp);
            }

            geo.Value = shp;

            return geo;
        }

        /// <summary>
        /// The converter is attached to JsonGeometry by its attribute.
        /// </summary>
        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(TGIS_Shape);
        }
    }

    /// <summary>
    /// A shape that is read from and written as GeoJSON.
    /// </summary>
    [JsonConverter(typeof(JsonGeometryConverter))]
    public struct JsonGeometry
    {
        /// <summary>
        /// The shape; null for no geometry.
        /// </summary>
        public TGIS_Shape Value;
    }

    /// <summary>
    /// The JSON answer of a REST operation.
    /// </summary>
    class RestAnswer
    {
        /// <summary>
        /// True when the operation succeeded.
        /// </summary>
        public bool Status;
        /// <summary>
        /// The result of the operation, null after an error.
        /// </summary>
        public Object Result;
        /// <summary>
        /// The error message, empty after success.
        /// </summary>
        public String Message;
    }

    /// <summary>
    /// Runs the REST operation of a sample page and builds its JSON answer: Status true and the operation's result,
    /// or Status false and the message of the exception the operation threw.
    /// </summary>
    public class RestHelper
    {
        private readonly RestAnswer oResult;
        private readonly HttpContext HttpContext;

        /// <summary>
        /// The operation: reads the parameters from the helper and returns the result to put in the answer.
        /// </summary>
        /// <param name="_context">helper of the request</param>
        /// <returns>result object to be returned in the JSON answer</returns>
        public delegate Object fnRest(RestHelper _context);

        /// <summary>
        /// Creates the helper of a request.
        /// </summary>
        /// <param name="_httpContext">context of the request</param>
        private RestHelper(HttpContext _httpContext)
        {
            oResult = new RestAnswer
            {
                Status = true,
                Message = ""
            };
            HttpContext = _httpContext;
        }

        /// <summary>
        /// Answers a REST request: runs the operation and returns the JSON answer as the result of the page handler.
        /// </summary>
        /// <param name="_httpContext">context of the request</param>
        /// <param name="_callback_rest">the operation</param>
        /// <returns>the JSON answer (always status 200; Status false in the JSON reports an error)</returns>
        public static IActionResult Answer(HttpContext _httpContext, fnRest _callback_rest)
        {
            var rest = new RestHelper(_httpContext);
            try
            {
                if (_callback_rest == null)
                    throw new Exception("Server error - RestHelper callback undefined");
                rest.oResult.Result = _callback_rest(rest);
            }
            catch (Exception ex)
            {
                rest.oResult.Status = false;
                rest.oResult.Message = ex.Message;
            }

            return new ContentResult
            {
                Content = rest.ToJson(rest.oResult),
                ContentType = "application/json; charset=utf-8",
                StatusCode = StatusCodes.Status200OK
            };
        }

        /// <summary>
        /// Message text to be included in the JSON answer when the operation succeeds; when it fails, the text of
        /// its exception is used instead.
        /// </summary>
        public string Message
        {
            get
            {
                return oResult.Message;
            }
            set
            {
                oResult.Message = value;
            }
        }

        /// <summary>
        /// HTTP method of the request: GET, POST etc.
        /// </summary>
        public string Method
        {
            get
            {
                return HttpContext.Request.Method;
            }
        }

        /// <summary>
        /// Returns a query parameter, or null when it is missing or empty.
        /// </summary>
        /// <param name="_name">query parameter name</param>
        /// <param name="_required">if true, a missing parameter throws an exception</param>
        /// <returns>parameter value or null</returns>
        /// <exception cref="Exception">if the parameter is missing and _required is true</exception>
        private string GetParam(string _name, bool _required)
        {
            StringValues val = HttpContext.Request.Query[_name];
            if (StringValues.IsNullOrEmpty(val))
            {
                if (_required)
                    throw new Exception(String.Format("Parameter '{0}' undefined", _name));
                return null;
            }
            return val.ToString();
        }

        /// <summary>
        /// Tests if a query parameter exists.
        /// </summary>
        /// <param name="_name">query parameter name</param>
        /// <returns>true if the parameter exists and is not empty</returns>
        public bool IsParam(string _name)
        {
            return (GetParam(_name, false) != null);
        }

        /// <summary>
        /// Returns a query parameter as an integer, or throws an exception if the parameter does not exist.
        /// </summary>
        /// <param name="_name">query parameter name</param>
        /// <returns>parameter value</returns>
        public int ParamAsInteger(string _name)
        {
            return int.Parse(GetParam(_name, true), NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Returns a query parameter as a double (a dot is the decimal separator, whatever the server culture), or
        /// throws an exception if the parameter does not exist.
        /// </summary>
        /// <param name="_name">query parameter name</param>
        /// <returns>parameter value</returns>
        public double ParamAsDouble(string _name)
        {
            return double.Parse(GetParam(_name, true), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Returns a query parameter as a string, or throws an exception if the parameter does not exist.
        /// </summary>
        /// <param name="_name">query parameter name</param>
        /// <returns>parameter value</returns>
        public string ParamAsString(string _name)
        {
            return GetParam(_name, true);
        }

        /// <summary>
        /// Returns a query parameter as a boolean ("true" or "false"), or throws an exception if the parameter does
        /// not exist.
        /// </summary>
        /// <param name="_name">query parameter name</param>
        /// <returns>parameter value</returns>
        public bool ParamAsBoolean(string _name)
        {
            return bool.Parse(GetParam(_name, true));
        }

        /// <summary>
        /// Serializes an object to JSON.
        /// </summary>
        /// <param name="_obj">object to serialize</param>
        /// <returns>JSON text</returns>
        public string ToJson(Object _obj)
        {
            return JsonConvert.SerializeObject(_obj, Formatting.None);
        }

        /// <summary>
        /// Deserializes JSON text to an object.
        /// </summary>
        /// <typeparam name="T">type of the object</typeparam>
        /// <param name="_txt">JSON text</param>
        /// <returns>the object</returns>
        public T FromJson<T>(String _txt)
        {
            return JsonConvert.DeserializeObject<T>(_txt);
        }

    }
}
