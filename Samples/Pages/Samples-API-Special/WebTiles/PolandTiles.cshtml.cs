/* WebTiles sample (PolandTiles page) - demonstrates tile addresses of other orders than the XYZ order of the
   TatukGIS tile service, with TatukGIS Developer Kernel for ASP.NET Core.

   The tiles of the Poland project are served by the tile service of the library: Startup adds the map "poland"
   (services.AddGisTiles) and maps its endpoints (endpoints.MapGisTiles), /tatukgis/tiles/poland/{z}/{x}/{y}.png,
   which Leaflet, OpenLayers and MapLibre use. This page answers the same tiles at the addresses of older clients.

   What the sample shows:
     - tile addresses in three orders: z/x/y (rows from the top, as Leaflet, OpenLayers and the TatukGIS WEBTILES
       layer with TilesOrder=DOWNRIGHT use), Google-style z-x-y with rows from the bottom, and Bing quadkeys
     - a tile of the tile service for an address of its own: the pool of viewers, the metatiles and the cache of
       the service are shared with the endpoints
     - the same page describing the tile URLs when it is opened without a tile

   Key TatukGIS API concepts shown here:
     - TGIS_TileService.GetTileAsync: a tile of a map of the tile service, from its cache or drawn now
     - TGIS_TileImage: the encoded tile with its ETag and time for HTTP caching
     - TGIS_TileOptions.TileTimeToLive: the lifetime of the tiles in the cache and in the browser
     - __Global.SetContext: the licence context of the request before drawing
*/

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Globalization;
using System.Threading.Tasks;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.WebTiles
{
    /// <summary>
    /// The tile server page: a tile when the request has a "tile" parameter, otherwise the description of the tile
    /// URLs.
    /// </summary>
    public class PolandTilesModel : PageModel
    {
        /// <summary>
        /// Name of the map of the tile service (Startup).
        /// </summary>
        private const string MAP = "poland";

        /// <summary>
        /// Highest level of the addresses of this page.
        /// </summary>
        private const int MAX_LEVEL = 20;

        /// <summary>
        /// Full address of this page, with its port, for the tile URLs shown on the page.
        /// </summary>
        public string ServerUrl { get; private set; }

        /// <summary>
        /// Address of the tile endpoint of the library, for the tile URLs shown on the page.
        /// </summary>
        public string TilesUrl { get; private set; }

        /// <summary>
        /// Answers a tile request, or shows the page when the request has no tile. The request gives the tile in the
        /// "tile" parameter (z/x/y.png, z-x-y.png or quadkey.png, .jpg for JPEG) and its order in "mode" (tms,
        /// google or bing; tms when missing).
        /// </summary>
        /// <param name="tiles">the tile service of the application</param>
        /// <returns>the page; the PNG or JPEG tile; 400 for a wrong tile address, 503 when all viewers stay busy, 500
        /// when the tile could not be drawn (the service logs the error)</returns>
        public async Task<IActionResult> OnGetAsync([FromServices] TGIS_TileService tiles)
        {
            if (!Request.Query.ContainsKey("tile"))
            {
                ServerUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}{Request.Path}";
                TilesUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}/tatukgis/tiles/{MAP}";
                return Page();
            }

            int level, col, row;
            TGIS_ImageFormat format;
            try
            {
                parseTile(Request.Query["mode"], Request.Query["tile"], out level, out col, out row, out format);
            }
            catch (FormatException e)
            {
                return text(StatusCodes.Status400BadRequest, e.Message);
            }

            TatukGIS.NDK.__Global.SetContext(Request.Host.Host);
            TGIS_TileImage tile;
            try
            {
                tile = await tiles.GetTileAsync(MAP, level, col, row, format, 1, HttpContext.RequestAborted);
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                return new EmptyResult(); // the client went away
            }
            catch (TimeoutException)
            {
                return text(StatusCodes.Status503ServiceUnavailable,
                            "All viewers of the tile server are busy, try again later.");
            }
            catch (Exception)
            {
                return text(StatusCodes.Status500InternalServerError,
                            "The tile was not drawn; the server log has the error.");
            }
            if (tile == null)
                return text(StatusCodes.Status404NotFound, "The map has no such tile.");

            Response.Headers.CacheControl = "public, max-age=" +
                ((long)tiles.Options.TileTimeToLive.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            Response.Headers.ETag = tile.ETag;
            return new FileContentResult(tile.Data, tile.ContentType);
        }

        /// <summary>
        /// Reads the tile address from the request parameters and checks it.
        /// </summary>
        /// <param name="_mode">tile order: tms (or empty), google or bing</param>
        /// <param name="_tile">tile name with its extension, e.g. 5/17/10.png</param>
        /// <param name="_level">zoom level of the tile</param>
        /// <param name="_col">column, from the left</param>
        /// <param name="_row">row, from the top</param>
        /// <param name="_format">Png or Jpeg</param>
        /// <exception cref="FormatException">the address is wrong; the message says why</exception>
        private static void parseTile(string _mode, string _tile, out int _level, out int _col, out int _row,
                                      out TGIS_ImageFormat _format)
        {
            if (string.IsNullOrEmpty(_tile))
                throw new FormatException("The 'tile' parameter is missing.");

            int dot = _tile.LastIndexOf('.');
            string ext = dot < 0 ? "" : _tile.Substring(dot + 1).ToLowerInvariant();
            if (ext == "png")
                _format = TGIS_ImageFormat.Png;
            else if ((ext == "jpg") || (ext == "jpeg"))
                _format = TGIS_ImageFormat.Jpeg;
            else
                throw new FormatException("The tile must end with .png or .jpg.");
            string name = _tile.Substring(0, dot);

            switch ((_mode ?? "").ToLowerInvariant())
            {
                case "":
                case "tms":
                    {
                        string[] parts = name.Split('/');
                        if (parts.Length != 3)
                            throw new FormatException("Expected: mode=tms&tile=level/col/row.png");
                        _level = number(parts[0]);
                        _col = number(parts[1]);
                        _row = number(parts[2]);
                        break;
                    }
                case "google":
                    {
                        string[] parts = name.Split('-');
                        if (parts.Length != 3)
                            throw new FormatException("Expected: mode=google&tile=level-col-row.png");
                        _level = number(parts[0]);
                        _col = number(parts[1]);
                        checkLevel(_level);
                        _row = (1 << _level) - number(parts[2]) - 1; // rows counted from the bottom
                        break;
                    }
                case "bing":
                    {
                        // each digit of a quadkey selects a quarter: bit 1 = right half, bit 2 = bottom half
                        _level = name.Length;
                        checkLevel(_level);
                        _col = 0;
                        _row = 0;
                        foreach (char ch in name)
                        {
                            if ((ch < '0') || (ch > '3'))
                                throw new FormatException("Expected: mode=bing&tile=quadkey.png (digits 0-3)");
                            _col = (_col << 1) | ((ch - '0') & 1);
                            _row = (_row << 1) | (((ch - '0') >> 1) & 1);
                        }
                        break;
                    }
                default:
                    throw new FormatException("The 'mode' parameter must be tms, google or bing.");
            }

            checkLevel(_level);
            int count = 1 << _level;
            if ((_col < 0) || (_col >= count) || (_row < 0) || (_row >= count))
                throw new FormatException($"Level {_level} has columns and rows from 0 to {count - 1}.");
        }

        /// <summary>
        /// Checks that a zoom level is one the page serves.
        /// </summary>
        /// <param name="_level">zoom level</param>
        /// <exception cref="FormatException">the level is out of range</exception>
        private static void checkLevel(int _level)
        {
            if ((_level < 0) || (_level > MAX_LEVEL))
                throw new FormatException($"The level must be from 0 to {MAX_LEVEL}.");
        }

        /// <summary>
        /// Reads a whole number of a tile address: digits only.
        /// </summary>
        /// <param name="_text">text of the number</param>
        /// <returns>the number</returns>
        /// <exception cref="FormatException">the text is not a number</exception>
        private static int number(string _text)
        {
            if (!int.TryParse(_text, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                throw new FormatException($"'{_text}' is not a tile number.");
            return value;
        }

        /// <summary>
        /// A plain text answer with a status code.
        /// </summary>
        private static ContentResult text(int _status, string _message)
        {
            return new ContentResult
            {
                StatusCode = _status,
                Content = _message,
                ContentType = "text/plain; charset=utf-8"
            };
        }
    }
}
