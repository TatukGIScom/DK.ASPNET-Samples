using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples
{
    /// <summary>
    /// A service of the Samples-API-Special/OgcFeatures page.
    /// </summary>
    /// <param name="Key">key the page sends</param>
    /// <param name="Title">text of the list of the page</param>
    /// <param name="Url">landing page of the OGC API</param>
    /// <param name="Collection">collection shown first</param>
    /// <param name="Filter">sample CQL2 filter of the collection shown first; empty when the service has none</param>
    public sealed record OgcFeaturesService(string Key, string Title, string Url, string Collection, string Filter);

    /// <summary>
    /// Server code of the map of the Samples-API-Special/OgcFeatures page (viewer tag attribute
    /// handler="ogc-features"), registered in Startup with AddGisViewerHandler. The map shows the countries of the
    /// world; the page adds collections of OGC API - Features services as TGIS_LayerOGCAPIFeatures layers, each with
    /// a CQL2 filter of its own and a limit of features, and asks what a click hit. The layer reads the features of
    /// the drawn extent page by page and keeps those of the last extent, so a redraw or a zoom inside the extent
    /// sends no request. A layer that cannot be drawn (the service does not answer, or refuses the request) is left
    /// out of the map by a handler of PaintExceptionEvent, and the page shows its error. Each user has a viewer of
    /// their own.
    /// </summary>
    /// <remarks>
    /// The server opens only the services of <see cref="Services"/>: the page sends a key of the list, never an
    /// address. A server that opens any address a browser sends can be made to read the addresses of the network
    /// it is in (server-side request forgery).
    /// </remarks>
    public sealed class OgcFeaturesSampleHandler : TGIS_ViewerHandler
    {
        /// <summary>
        /// The services of the page: public demonstration services of OGC API - Features.
        /// </summary>
        public static readonly IReadOnlyList<OgcFeaturesService> Services = new[]
        {
            new OgcFeaturesService("ldproxy", "ldproxy demo: topographic data of Daraa (CQL2 filters)",
                                   "https://demo.ldproxy.net/daraa", "TransportationGroundCrv", "RTY IN (1, 2)"),
            new OgcFeaturesService("pygeoapi", "pygeoapi demo: lakes, windmills, castles... (no filters)",
                                   "https://demo.pygeoapi.io/master", "lakes", ""),
        };

        private const string Prefix = "ogc_";          // names of the layers of a service
        private const int MaxLayers = 8;
        private const int MaxFilterLength = 500;
        private const int DefaultMaxFeatures = 2000;
        private static readonly TimeSpan listLife = TimeSpan.FromMinutes(10);

        // the collections of each service, read once for all users and kept for some minutes
        private static readonly ConcurrentDictionary<string, (DateTime Time, List<OgcCollection> List)> collections =
            new ConcurrentDictionary<string, (DateTime, List<OgcCollection>)>();

        private static readonly TGIS_Color[] colors =
        {
            TGIS_Color.FromRGB(230, 85, 13), TGIS_Color.FromRGB(49, 130, 189), TGIS_Color.FromRGB(49, 163, 84),
            TGIS_Color.FromRGB(117, 107, 177), TGIS_Color.FromRGB(214, 39, 40), TGIS_Color.FromRGB(140, 86, 75),
            TGIS_Color.FromRGB(23, 190, 207), TGIS_Color.FromRGB(188, 189, 34),
        };

        // the errors of the layers in the last maps of each viewer, by layer name; given to the page once
        private static readonly ConditionalWeakTable<TGIS_ViewerWeb, ConcurrentDictionary<string, string>> errors =
            new ConditionalWeakTable<TGIS_ViewerWeb, ConcurrentDictionary<string, string>>();

        private sealed record OgcCollection(string Id, string Title);

        /// <summary>
        /// The countries of the world under the layers of the services.
        /// </summary>
        public override void OnLoad(TGIS_ViewerContext _context)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            gis.Close();
            gis.Color = TGIS_Color.FromRGB(214, 230, 242);
            TGIS_LayerSHP world = new TGIS_LayerSHP
            {
                Path = gis.MapContentRootPath("/App_Data/WorldDCW/world.shp"),
                Name = "countries",
                Caption = "Countries",
            };
            world.Params.Area.Color = TGIS_Color.FromRGB(242, 239, 230);
            world.Params.Area.OutlineColor = TGIS_Color.FromRGB(150, 150, 150);
            gis.Add(world);
            gis.FullExtent();

            // without a handler of PaintExceptionEvent the error of one layer stops the whole map (an error 500
            // for the page); with it the viewer draws the other layers
            if (!errors.TryGetValue(gis, out _) && gis.Viewer.GetViewer() is TGIS_Viewer viewer)
            {
                ConcurrentDictionary<string, string> found = errors.GetValue(gis, _ => new ConcurrentDictionary<string, string>());
                viewer.PaintExceptionEvent += (_sender, _e) =>
                    found[_e.Exception.Layer ?? ""] = Reason(_e.Exception.ExceptionMessage);
            }
        }

        /// <summary>
        /// Commands of the page (GIS.Invoke):
        /// "collections" { service }: the collections of a service;
        /// "add" { service, collection, filter, max }: a layer of a collection, the map zoomed to it;
        /// "remove" { name }: a layer of a service removed;
        /// "layers": the layers of the services with the number of features they hold and the errors of the last
        /// maps;
        /// "identify" { x, y, tolerance }: the feature at a point (map units), selected on the map.
        /// Each answers { error } when it cannot be done.
        /// </summary>
        public override object OnCommand(TGIS_ViewerContext _context, string _name, JsonElement _args)
        {
            try
            {
                switch (_name)
                {
                    case "collections":
                        return CollectionsOf(_args);
                    case "add":
                        return Add(_context, _args);
                    case "remove":
                        return Remove(_context, _args);
                    case "layers":
                        return Layers(_context.Viewer);
                    case "identify":
                        return Identify(_context, _args);
                    default:
                        return null;
                }
            }
            catch (Exception e)
            {
                // a service that does not answer or answers an error
                return new { error = e.Message };
            }
        }

        private static object CollectionsOf(JsonElement _args)
        {
            OgcFeaturesService service = Find(Text(_args, "service"));
            if (service == null)
                return new { error = "Unknown service." };
            List<OgcCollection> list = Collections(service);
            if (list.Count == 0)
                return new { error = "The service " + service.Url + " did not answer." };
            return new
            {
                collection = service.Collection,
                filter = service.Filter,
                collections = list.Select(c => new { id = c.Id, title = c.Title }),
            };
        }

        private static object Add(TGIS_ViewerContext _context, JsonElement _args)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            OgcFeaturesService service = Find(Text(_args, "service"));
            if (service == null)
                return new { error = "Unknown service." };
            // only a collection that the service lists: the id becomes a part of the addresses of the requests
            string id = Text(_args, "collection");
            OgcCollection collection = Collections(service).FirstOrDefault(c => c.Id == id);
            if (collection == null)
                return new { error = "The service has no such collection." };
            string filter = (Text(_args, "filter") ?? "").Trim();
            if (filter.Length > MaxFilterLength)
                return new { error = "The filter is too long." };
            int max = Number(_args, "max", DefaultMaxFeatures);
            if (max < 1 || max > 10000)
                return new { error = "The limit of features is 1 to 10000." };

            List<TGIS_LayerOGCAPIFeatures> layers = ServiceLayers(gis);
            if (layers.Count >= MaxLayers)
                return new { error = "Remove a layer first: the map shows " + MaxLayers + " layers at most." };
            int n = 1;
            while (gis.Get(Prefix + n) != null)
                n++;

            TGIS_LayerOGCAPIFeatures lv = new TGIS_LayerOGCAPIFeatures
            {
                Name = Prefix + n,
                Caption = filter.Length == 0 ? collection.Title : collection.Title + " [" + filter + "]",
                ServiceURL = service.Url,
                CollectionId = collection.Id,
                CqlFilter = filter,
                MaxFeatures = max,
            };
            Style(lv, colors[(n - 1) % colors.Length]);
            gis.Add(lv);

            // the first page of features, read now: a service that refuses the filter (or the request) answers an
            // error, and the layer is removed; the map reads the next pages
            try
            {
                foreach (TGIS_Shape _ in lv.Loop(lv.Extent))
                    break;
            }
            catch (Exception e)
            {
                gis.Delete(lv.Name);
                return new { error = "The service refused the request: " + Reason(e.Message) };
            }

            // the extent of the collection, as the service gives it
            TGIS_Extent ext = lv.ProjectedExtent;
            if (ext.XMax > ext.XMin && ext.YMax > ext.YMin)
                gis.VisibleExtent = ext;
            _context.Redraw = true;
            return new { name = lv.Name, caption = lv.Caption };
        }

        private static object Remove(TGIS_ViewerContext _context, JsonElement _args)
        {
            string name = Text(_args, "name");
            if (string.IsNullOrEmpty(name) || !name.StartsWith(Prefix, StringComparison.Ordinal) ||
                _context.Viewer.Get(name) == null)
                return new { error = "No such layer." };
            _context.Viewer.Delete(name);
            _context.Redraw = true;
            return new { name };
        }

        private static object Layers(TGIS_ViewerWeb _gis)
        {
            Dictionary<string, string> last = new Dictionary<string, string>();
            if (errors.TryGetValue(_gis, out ConcurrentDictionary<string, string> found))
                foreach (string name in found.Keys.ToList())
                    if (found.TryRemove(name, out string reason))
                        last[name] = reason;
            return ServiceLayers(_gis).Select(lv => new
            {
                name = lv.Name,
                caption = lv.Caption,
                features = lv.FeatureCount,
                max = lv.MaxFeatures,
                error = last.TryGetValue(lv.Name, out string reason) ? reason : null,
            }).ToList();
        }

        /// <summary>
        /// The feature at a point: the topmost visible layer of a service first, then the countries. The feature
        /// of a service is selected on the map.
        /// </summary>
        private static object Identify(TGIS_ViewerContext _context, JsonElement _args)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            double x = Number(_args, "x"), y = Number(_args, "y"), tolerance = Number(_args, "tolerance");
            if (double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(tolerance) || tolerance <= 0)
                return new { error = "Give the point and the tolerance." };

            bool selected = false;
            foreach (TGIS_LayerOGCAPIFeatures lv in ServiceLayers(gis))
            {
                if (lv.GetSelectedCount() > 0)
                    selected = true;
                lv.DeselectAll();
            }

            TGIS_Shape shp = gis.Viewer.Locate(new TGIS_Point(x, y), tolerance, true) as TGIS_Shape;
            if (shp == null)
            {
                _context.Redraw = selected;
                return new { found = false };
            }
            TGIS_LayerVector layer = shp.Layer;
            if (layer is TGIS_LayerOGCAPIFeatures)
            {
                shp.IsSelected = true;
                _context.Redraw = true;
            }
            else
                _context.Redraw = selected;

            List<string[]> fields = new List<string[]>();
            for (int i = 0; i < layer.Fields.Count && fields.Count < 25; i++)
            {
                TGIS_FieldInfo f = layer.FieldInfo(i);
                if (f.Deleted || f.Temporary)
                    continue;
                fields.Add(new[] { f.NewName, Convert.ToString(shp.GetField(f.NewName), CultureInfo.InvariantCulture) });
            }
            return new { found = true, layer = layer.Caption, uid = shp.Uid, fields };
        }

        /// <summary>
        /// Points, lines and areas of a layer in one color: areas half transparent.
        /// </summary>
        private static void Style(TGIS_LayerVector _lv, TGIS_Color _color)
        {
            _lv.Params.Area.Color = TGIS_Color.FromARGB(128, _color.R, _color.G, _color.B);
            _lv.Params.Area.OutlineColor = _color;
            _lv.Params.Line.Color = _color;
            _lv.Params.Line.WidthAsText = "SIZE:1.5pt";
            _lv.Params.Marker.Color = _color;
            _lv.Params.Marker.OutlineColor = TGIS_Color.FromRGB(255, 255, 255);
            _lv.Params.Marker.SizeAsText = "SIZE:7pt";
            _lv.Params.Marker.Style = TGIS_MarkerStyle.Circle;
        }

        /// <summary>
        /// The problem as the service gives it (the detail of an RFC 9457 answer), otherwise the message.
        /// </summary>
        private static string Reason(string _message)
        {
            if (string.IsNullOrEmpty(_message))
                return "unknown error";
            Match m = Regex.Match(_message, "\"detail\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.)*\")");
            if (m.Success)
            {
                try
                {
                    return JsonSerializer.Deserialize<string>(m.Groups[1].Value);
                }
                catch (JsonException)
                {
                }
            }
            return _message;
        }

        private static List<OgcCollection> Collections(OgcFeaturesService _service)
        {
            if (collections.TryGetValue(_service.Key, out var known) && DateTime.UtcNow - known.Time < listLife)
                return known.List;

            List<OgcCollection> list = new List<OgcCollection>();
            TGIS_LayerOGCAPIFeatures probe = new TGIS_LayerOGCAPIFeatures { ServiceURL = _service.Url };
            try
            {
                // the collections with features; empty when the service did not answer
                var infos = probe.GetAvailableLayers();
                for (int i = 0; i < infos.Count; i++)
                    list.Add(new OgcCollection(infos[i].Name,
                                               string.IsNullOrEmpty(infos[i].Caption) ? infos[i].Name : infos[i].Caption));
            }
            finally
            {
                (probe as IDisposable)?.Dispose();
            }
            if (list.Count > 0)
                collections[_service.Key] = (DateTime.UtcNow, list);
            return list;
        }

        private static List<TGIS_LayerOGCAPIFeatures> ServiceLayers(TGIS_ViewerWeb _gis) =>
            _gis.Items.OfType<TGIS_LayerOGCAPIFeatures>().Where(lv => lv.Name.StartsWith(Prefix, StringComparison.Ordinal))
                .ToList();

        private static OgcFeaturesService Find(string _key) => Services.FirstOrDefault(s => s.Key == _key);

        private static string Text(JsonElement _args, string _name) =>
            _args.ValueKind == JsonValueKind.Object && _args.TryGetProperty(_name, out JsonElement v) &&
            v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static double Number(JsonElement _args, string _name) =>
            _args.ValueKind == JsonValueKind.Object && _args.TryGetProperty(_name, out JsonElement v) &&
            v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;

        private static int Number(JsonElement _args, string _name, int _default) =>
            _args.ValueKind == JsonValueKind.Object && _args.TryGetProperty(_name, out JsonElement v) &&
            v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) ? i : _default;
    }
}
