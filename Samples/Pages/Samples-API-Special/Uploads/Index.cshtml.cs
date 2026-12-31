/* Uploads sample - vector files of the user on the map, with TatukGIS Developer Kernel for ASP.NET Core.

   What the sample shows:
     - a file uploaded from the page (a form post with the antiforgery token; IFormFile): GeoJSON, KML, KMZ, GPX, GML
       or a shapefile in a zip
     - the file opened by the DK (TGIS_Utils.GisCreateLayer) and copied into a layer in memory of the viewer of the
       user (ImportLayer), then deleted: the server keeps no files of its users
     - the page model works with the viewer of the page by its id while no other request does (UseViewerAsync)
     - the limits of an upload of a public server:
         10 MB, the formats of a list, the names of the files on the server chosen by the server;
         a zip with one shapefile whose files are written flat under the names of the server (no "zip slip": a name
         in a zip cannot point out of the folder), at most 50 files and 50 MB unzipped (a zip bomb);
         at most 100 000 features;
         the links of a KML file (NetworkLink, the href of icons and overlays) removed before the DK reads it: the
         DK follows them to files of the server and to other servers, which a file of a user must not make it do
   Key TatukGIS API concepts shown here:
     - TGIS_Utils.GisCreateLayer, TGIS_LayerVector.ImportLayer, TGIS_LayerVector in memory
     - IGIS_Service.ViewerControl, IGIS_Service.UseViewerAsync
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_Special.Uploads
{
    /// <summary>
    /// Uploads page: vector files of the user as layers of the map. The map is set up by the viewer handler
    /// "uploads" (App_Code/UploadsSampleHandler.cs); this model takes the files.
    /// </summary>
    [RequestSizeLimit(MaxRequest)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequest)]
    [RefuseLargeRequest(MaxRequest)]
    public class IndexModel : PageModel
    {
        /// <summary>
        /// The most bytes of a request: the file and the fields of the form.
        /// </summary>
        public const long MaxRequest = MaxFile + 64 * 1024;

        private const long MaxFile = 10L * 1024 * 1024;            // 10 MB
        private const long MaxUnzipped = 50L * 1024 * 1024;         // the files of a zip together
        private const int MaxEntries = 50;                          // the files of a zip

        // the formats of a file, by its extension; a shapefile comes in a zip
        private static readonly string[] fileTypes = { ".geojson", ".json", ".kml", ".kmz", ".gpx", ".gml", ".zip" };
        private static readonly string[] shapefileParts = { ".shp", ".shx", ".dbf", ".prj", ".cpg" };

        private readonly IGIS_Service _gisService;

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// The page: the viewer tag sets up the map.
        /// </summary>
        public void OnGet()
        {
        }

        /// <summary>
        /// Page handler: a file of the user as a new layer of the map of the page.
        /// </summary>
        /// <param name="file">the uploaded file</param>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <returns>
        /// { name, caption, features, fields, links } (links: the links of a KML file removed) or { error };
        /// NotFound when the server no longer has the viewer
        /// </returns>
        public async Task<IActionResult> OnPostUploadAsync(IFormFile file, string gis_id)
        {
            TGIS_ViewerWeb gis = _gisService.ViewerControl(gis_id, false);
            if (gis == null)
                return NotFound(); // the server no longer has the viewer: the page loads again
            if (file == null || file.Length == 0)
                return Error("Choose a file.");
            if (file.Length > MaxFile)
                return Error("The file is larger than 10 MB.");
            string ext = Path.GetExtension(file.FileName ?? "").ToLowerInvariant();
            if (!fileTypes.Contains(ext))
                return Error("Upload a GeoJSON, KML, KMZ, GPX or GML file, or a shapefile in a zip.");

            // a folder of this request only; the names of the files in it are chosen here
            string folder = Path.Combine(Path.GetTempPath(), "tatukgis-upload-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path;
                int links = 0;
                switch (ext)
                {
                    case ".zip":
                        (path, string error) = await UnzipShapefile(file, folder);
                        if (path == null)
                            return Error(error);
                        break;
                    case ".kml":
                    case ".kmz":
                        path = Path.Combine(folder, "upload.kml");
                        using (MemoryStream kml = await ReadKml(file, ext == ".kmz"))
                        {
                            if (kml == null)
                                return Error("The KMZ file has no KML document, or it is larger than 50 MB unzipped.");
                            links = CleanKml(kml, path);
                        }
                        break;
                    default:
                        path = Path.Combine(folder, "upload" + ext);
                        using (FileStream fs = System.IO.File.Create(path))
                            await file.CopyToAsync(fs);
                        break;
                }
                string caption = Caption(file.FileName);
                return new JsonResult(await _gisService.UseViewerAsync(gis,
                    v => Samples.UploadsSampleHandler.AddFile(v, path, caption, links), HttpContext));
            }
            catch (InvalidDataException)
            {
                return Error("The zip is damaged.");
            }
            catch (XmlException e)
            {
                return Error("The KML file is not valid XML: " + e.Message);
            }
            finally
            {
                // the layer is in memory: the files go
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        /// <summary>
        /// The shapefile of a zip written to the folder as upload.shp, upload.shx, upload.dbf... The names in the zip
        /// are only compared, never used as paths.
        /// </summary>
        private static async Task<(string Path, string Error)> UnzipShapefile(IFormFile _file, string _folder)
        {
            using ZipArchive zip = await OpenZip(_file);
            if (zip.Entries.Count > MaxEntries)
                return (null, "The zip has more than " + MaxEntries + " files.");
            ZipArchiveEntry[] shp = zip.Entries.Where(e => EntryExtension(e) == ".shp").ToArray();
            if (shp.Length != 1)
                return (null, "The zip must have one shapefile: a .shp file with its .shx and .dbf files.");
            string name = Path.GetFileNameWithoutExtension(EntryName(shp[0]));

            long total = 0;
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string ext = EntryExtension(entry);
                if (!shapefileParts.Contains(ext) ||
                    !string.Equals(Path.GetFileNameWithoutExtension(EntryName(entry)), name, StringComparison.OrdinalIgnoreCase))
                    continue;
                using Stream src = entry.Open();
                using FileStream dst = System.IO.File.Create(Path.Combine(_folder, "upload" + ext));
                long written = await CopyAtMost(src, dst, MaxUnzipped - total);
                if (written < 0)
                    return (null, "The files of the zip are larger than 50 MB together.");
                total += written;
            }
            if (!System.IO.File.Exists(Path.Combine(_folder, "upload.shx")) ||
                !System.IO.File.Exists(Path.Combine(_folder, "upload.dbf")))
                return (null, "The zip must have one shapefile: a .shp file with its .shx and .dbf files.");
            return (Path.Combine(_folder, "upload.shp"), null);
        }

        /// <summary>
        /// The KML document of the upload: the file itself, or of a KMZ file its doc.kml (or its first .kml file);
        /// null when a KMZ file has none or it is too large.
        /// </summary>
        private static async Task<MemoryStream> ReadKml(IFormFile _file, bool _kmz)
        {
            MemoryStream result = new MemoryStream();
            if (!_kmz)
            {
                await _file.CopyToAsync(result);
                result.Position = 0;
                return result;
            }
            using ZipArchive zip = await OpenZip(_file);
            ZipArchiveEntry doc =
                zip.Entries.FirstOrDefault(e => string.Equals(e.FullName, "doc.kml", StringComparison.OrdinalIgnoreCase)) ??
                zip.Entries.Take(MaxEntries).FirstOrDefault(e => EntryExtension(e) == ".kml");
            if (doc == null)
            {
                result.Dispose();
                return null;
            }
            using (Stream src = doc.Open())
                if (await CopyAtMost(src, result, MaxUnzipped) < 0)
                {
                    result.Dispose();
                    return null;
                }
            result.Position = 0;
            return result;
        }

        /// <summary>
        /// A KML document without links, written to a file: its NetworkLink elements and the href of its icons,
        /// overlays and models are removed. The DK reads the files of these links, local and over HTTP; the server
        /// must not read its own files or call other servers for a file of a user. The document is read without
        /// a DTD: no entities, nothing read from elsewhere.
        /// </summary>
        /// <returns>the number of links removed</returns>
        private static int CleanKml(Stream _kml, string _path)
        {
            XmlReaderSettings settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null,
                MaxCharactersInDocument = MaxUnzipped,
            };
            XDocument doc;
            using (XmlReader reader = XmlReader.Create(_kml, settings))
                doc = XDocument.Load(reader);

            List<XElement> links = doc.Descendants().Where(e => e.Name.LocalName == "NetworkLink" ||
                (e.Name.LocalName == "href" && !e.Ancestors().Any(a => a.Name.LocalName == "NetworkLink"))).ToList();
            foreach (XElement link in links)
                link.Remove();

            using (XmlWriter writer = XmlWriter.Create(_path, new XmlWriterSettings { Encoding = new UTF8Encoding(false) }))
                doc.Save(writer);
            return links.Count;
        }

        /// <summary>
        /// A zip of the upload in memory: ZipArchive reads a stream it can seek (10 MB at most).
        /// </summary>
        private static async Task<ZipArchive> OpenZip(IFormFile _file)
        {
            MemoryStream copy = new MemoryStream();
            await _file.CopyToAsync(copy);
            copy.Position = 0;
            return new ZipArchive(copy, ZipArchiveMode.Read); // disposes the copy with itself
        }

        /// <summary>
        /// Copies at most _limit bytes; -1 when the source has more (the size in a zip may not be true).
        /// </summary>
        private static async Task<long> CopyAtMost(Stream _src, Stream _dst, long _limit)
        {
            byte[] buffer = new byte[81920];
            long total = 0;
            int n;
            while ((n = await _src.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                total += n;
                if (total > _limit)
                    return -1;
                await _dst.WriteAsync(buffer, 0, n);
            }
            return total;
        }

        // the name of a file in a zip without its folders (both separators: a zip from any system)
        private static string EntryName(ZipArchiveEntry _entry)
        {
            string name = _entry.FullName ?? "";
            int slash = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));
            return slash >= 0 ? name.Substring(slash + 1) : name;
        }

        private static string EntryExtension(ZipArchiveEntry _entry) =>
            Path.GetExtension(EntryName(_entry)).ToLowerInvariant();

        // the name of the file of the user for the legend: without folders, control characters, at most 60 chars
        private static string Caption(string _fileName)
        {
            string name = new string((_fileName ?? "").Where(c => !char.IsControl(c)).ToArray());
            int slash = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));
            if (slash >= 0)
                name = name.Substring(slash + 1);
            name = name.Trim();
            if (name.Length > 60)
                name = name.Substring(0, 60);
            return name.Length == 0 ? "file" : name;
        }

        private static JsonResult Error(string _message) => new JsonResult(new { error = _message });
    }

    /// <summary>
    /// A request larger than the limit refused at once by its Content-Length, with 413 and { error }. The antiforgery
    /// check of a post runs before the handler and reads the form: a too large form would fail it, as 400 with an
    /// error in the log. This filter checks authorization first.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class RefuseLargeRequestAttribute : Attribute, IAuthorizationFilter, IOrderedFilter
    {
        /// <summary>
        /// Creates the filter.
        /// </summary>
        /// <param name="_bytes">the most bytes of a request</param>
        public RefuseLargeRequestAttribute(long _bytes)
        {
            Bytes = _bytes;
        }

        /// <summary>
        /// The most bytes of a request.
        /// </summary>
        public long Bytes { get; }

        /// <summary>
        /// Before the antiforgery check (its order is 1000).
        /// </summary>
        public int Order => 0;

        /// <summary>
        /// Refuses a request whose Content-Length is over the limit; a request without one is limited while it is
        /// read (RequestSizeLimit).
        /// </summary>
        public void OnAuthorization(AuthorizationFilterContext context)
        {
            if (context.HttpContext.Request.ContentLength > Bytes)
                context.Result = new JsonResult(new { error = "The file is larger than 10 MB." })
                {
                    StatusCode = StatusCodes.Status413PayloadTooLarge,
                };
        }
    }
}
