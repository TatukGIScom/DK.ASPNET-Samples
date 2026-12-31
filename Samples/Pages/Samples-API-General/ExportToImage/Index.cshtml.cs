/*
  ExportToImage: the visible map as an image file for the user to download.

  What it shows:
   - TGIS_ViewerWeb.ExportToImage: the map of an extent drawn again at the size and density asked for, written
     to a PNG, JPEG or GeoTIFF file
   - IGIS_Service.UseViewerAsync: one request at a time works with the viewer of the user
   - a FileResult: the file goes to the browser as a download and is deleted on the server; nothing is kept in
     the application folder
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.IO;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.ExportToImage
{
    /// <summary>
    /// The page of the ExportToImage sample: the map comes from the attributes of the viewer tag; this model only
    /// answers the export.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The model with the service of the viewers.
        /// </summary>
        /// <param name="gisService">the service of the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// The page.
        /// </summary>
        public void OnGet()
        {
        }

        /// <summary>
        /// Page handler of the download link: the visible extent of the viewer as an image file.
        /// </summary>
        /// <param name="id">id of the viewer of the page</param>
        /// <param name="format">png, jpg or tif (GeoTIFF)</param>
        /// <param name="width">width of the image in pixels, 64 to 4096; the height follows the extent</param>
        /// <param name="dpi">density of the image: sizes of symbols and labels follow it</param>
        /// <returns>the file; NotFound when the server no longer has the viewer; BadRequest for another format</returns>
        public async Task<IActionResult> OnGetExport(string id, string format, int width = 1024, int dpi = 96)
        {
            string ext, type;
            switch ((format ?? "").ToLowerInvariant())
            {
                case "png": ext = ".png"; type = "image/png"; break;
                case "jpg": ext = ".jpg"; type = "image/jpeg"; break;
                case "tif": ext = ".tif"; type = "image/tiff"; break;
                default: return BadRequest();
            }
            width = Math.Clamp(width, 64, 4096);
            dpi = Math.Clamp(dpi, 72, 600);

            TGIS_ViewerWeb gis = _gisService.ViewerControl(id, false);
            if (gis == null)
                return NotFound(); // the server no longer has the viewer

            // a folder of this export only: the image and what its format writes with it (world file, projection)
            string folder = Path.Combine(Path.GetTempPath(), "tatukgis-export-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, "map" + ext);
                // one request at a time works with a viewer: the export waits for the requests of the map
                await _gisService.UseViewerAsync(gis, v =>
                {
                    v.ExportToImage(path, v.VisibleExtent, width, 0, 90, TGIS_LayerPixelSubFormat.DefaultSubFormat(), dpi);
                    return true;
                }, HttpContext, HttpContext.RequestAborted);
                byte[] data = await System.IO.File.ReadAllBytesAsync(path, HttpContext.RequestAborted);
                return File(data, type, "map" + ext);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
