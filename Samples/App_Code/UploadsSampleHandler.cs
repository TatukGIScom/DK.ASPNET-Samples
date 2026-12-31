using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples
{
    /// <summary>
    /// Server code of the map of the Samples-API-Special/Uploads page (viewer tag attribute handler="uploads"),
    /// registered in Startup with AddGisViewerHandler. The page uploads vector files (its page model saves them in a
    /// temporary folder and calls <see cref="AddFile"/>); each file becomes a layer in memory of the viewer of the
    /// user over the countries of the world, and the files are deleted at once. The page zooms to a layer, removes
    /// it, lists the layers and asks what a click hit. Each user has a viewer of their own: the layers of a user are
    /// not shown to others.
    /// </summary>
    public sealed class UploadsSampleHandler : TGIS_ViewerHandler
    {
        /// <summary>
        /// The most features of a file.
        /// </summary>
        public const int MaxFeatures = 100000;

        private const string Prefix = "upload_"; // names of the layers of the files
        private const int MaxLayers = 8;

        private static readonly TGIS_Color[] colors =
        {
            TGIS_Color.FromRGB(230, 85, 13), TGIS_Color.FromRGB(49, 130, 189), TGIS_Color.FromRGB(49, 163, 84),
            TGIS_Color.FromRGB(117, 107, 177), TGIS_Color.FromRGB(214, 39, 40), TGIS_Color.FromRGB(140, 86, 75),
            TGIS_Color.FromRGB(23, 190, 207), TGIS_Color.FromRGB(188, 189, 34),
        };

        // the errors of the layers in the last maps of each viewer, by layer name; given to the page once
        private static readonly ConditionalWeakTable<TGIS_ViewerWeb, ConcurrentDictionary<string, string>> errors =
            new ConditionalWeakTable<TGIS_ViewerWeb, ConcurrentDictionary<string, string>>();

        /// <summary>
        /// The countries of the world under the layers of the files.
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

            // a layer that cannot be drawn is left out of the map; without a handler of PaintExceptionEvent its error
            // stops the whole map
            if (!errors.TryGetValue(gis, out _) && gis.Viewer.GetViewer() is TGIS_Viewer viewer)
            {
                ConcurrentDictionary<string, string> found = errors.GetValue(gis, _ => new ConcurrentDictionary<string, string>());
                viewer.PaintExceptionEvent += (_sender, _e) =>
                    found[_e.Exception.Layer ?? ""] = _e.Exception.ExceptionMessage;
            }
        }

        /// <summary>
        /// A vector file as a new layer in memory of the viewer: the file is read, its features and fields are
        /// copied (ImportLayer) and the file is closed, so the caller can delete it. Call it while the request works
        /// with the viewer (UseViewerAsync).
        /// </summary>
        /// <param name="_gis">the viewer of the user</param>
        /// <param name="_path">the file; its extension tells its format</param>
        /// <param name="_caption">the caption of the layer: the name of the file of the user</param>
        /// <param name="_links">the links the caller removed from the file, given back to the page</param>
        /// <returns>{ name, caption, features, fields, links } or { error }</returns>
        public static object AddFile(TGIS_ViewerWeb _gis, string _path, string _caption, int _links)
        {
            if (FileLayers(_gis).Count >= MaxLayers)
                return new { error = "Remove a layer first: the map shows " + MaxLayers + " files at most." };

            TGIS_Layer layer = null;
            TGIS_LayerVector lv = null;
            try
            {
                layer = TGIS_Utils.GisCreateLayer("file", _path);
                if (layer == null)
                    return new { error = "The DK does not read this file." };
                layer.Open();
                if (layer is not TGIS_LayerVector src)
                    return new { error = "The file has no vector features." };

                int count = 0;
                foreach (TGIS_Shape _ in src.Loop())
                    if (++count > MaxFeatures)
                        return new { error = "The file has more than " + MaxFeatures + " features." };
                if (count == 0)
                    return new { error = "The file has no features." };

                int n = 1;
                while (_gis.Get(Prefix + n) != null)
                    n++;
                lv = new TGIS_LayerVector { Name = Prefix + n, Caption = _caption, UseConfig = false, CS = src.CS };
                Style(lv, colors[(n - 1) % colors.Length]);
                // a layer in memory gets its shapes after it is added to the viewer
                _gis.Add(lv);
                lv.ImportLayer(src, src.Extent, TGIS_ShapeType.Unknown, "", false);
                lv.RecalcExtent();
                Zoom(_gis, lv);

                List<string> fields = new List<string>();
                for (int i = 0; i < lv.Fields.Count; i++)
                    if (!lv.FieldInfo(i).Deleted && !lv.FieldInfo(i).Temporary)
                        fields.Add(lv.FieldInfo(i).NewName);
                return new { name = lv.Name, caption = lv.Caption, features = count, fields, links = _links };
            }
            catch (Exception e)
            {
                if (lv != null && _gis.Get(lv.Name) != null)
                    _gis.Delete(lv.Name);
                return new { error = "The file could not be read: " + e.Message };
            }
            finally
            {
                // the file is closed: the caller deletes it
                (layer as IDisposable)?.Dispose();
            }
        }

        /// <summary>
        /// Commands of the page (GIS.Invoke):
        /// "zoom" { name }: the map zoomed to a layer of a file;
        /// "remove" { name }: a layer of a file removed;
        /// "layers": the layers of the files with their features and the errors of the last maps;
        /// "identify" { x, y, tolerance }: the feature at a point (map units), selected on the map.
        /// Each answers { error } when it cannot be done.
        /// </summary>
        public override object OnCommand(TGIS_ViewerContext _context, string _name, JsonElement _args)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            switch (_name)
            {
                case "zoom":
                    if (FileLayer(gis, Text(_args, "name")) is not TGIS_LayerVector zoomed)
                        return new { error = "No such layer." };
                    Zoom(gis, zoomed);
                    _context.Redraw = true;
                    return new { name = zoomed.Name };
                case "remove":
                    if (FileLayer(gis, Text(_args, "name")) is not TGIS_LayerVector removed)
                        return new { error = "No such layer." };
                    gis.Delete(removed.Name);
                    _context.Redraw = true;
                    return new { name = removed.Name };
                case "layers":
                    return Layers(gis);
                case "identify":
                    return Identify(_context, _args);
                default:
                    return null;
            }
        }

        private static object Layers(TGIS_ViewerWeb _gis)
        {
            Dictionary<string, string> last = new Dictionary<string, string>();
            if (errors.TryGetValue(_gis, out ConcurrentDictionary<string, string> found))
                foreach (string name in found.Keys.ToList())
                    if (found.TryRemove(name, out string reason))
                        last[name] = reason;
            return FileLayers(_gis).Select(lv => new
            {
                name = lv.Name,
                caption = lv.Caption,
                features = lv.Items.Count,
                error = last.TryGetValue(lv.Name, out string reason) ? reason : null,
            }).ToList();
        }

        /// <summary>
        /// The feature at a point: the topmost visible layer first; a feature of a file is selected on the map.
        /// </summary>
        private static object Identify(TGIS_ViewerContext _context, JsonElement _args)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            double x = Number(_args, "x"), y = Number(_args, "y"), tolerance = Number(_args, "tolerance");
            if (double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(tolerance) || tolerance <= 0)
                return new { error = "Give the point and the tolerance." };

            bool selected = false;
            foreach (TGIS_LayerVector lv in FileLayers(gis))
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
            if (layer.Name.StartsWith(Prefix, StringComparison.Ordinal))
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
        /// The map zoomed to a layer; a little more than a point or a line along an axis.
        /// </summary>
        private static void Zoom(TGIS_ViewerWeb _gis, TGIS_LayerVector _lv)
        {
            TGIS_Extent ext = _lv.ProjectedExtent;
            double margin = Math.Max(Math.Max(ext.XMax - ext.XMin, ext.YMax - ext.YMin) * 0.05,
                                     _gis.CS is TGIS_CSProjectedCoordinateSystem ? 1000 : 0.01);
            if (ext.XMax >= ext.XMin && ext.YMax >= ext.YMin)
                _gis.VisibleExtent = new TGIS_Extent(ext.XMin - margin, ext.YMin - margin, ext.XMax + margin, ext.YMax + margin);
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

        private static TGIS_LayerVector FileLayer(TGIS_ViewerWeb _gis, string _name) =>
            string.IsNullOrEmpty(_name) || !_name.StartsWith(Prefix, StringComparison.Ordinal) ? null :
            _gis.Get(_name) as TGIS_LayerVector;

        private static List<TGIS_LayerVector> FileLayers(TGIS_ViewerWeb _gis) =>
            _gis.Items.OfType<TGIS_LayerVector>().Where(lv => lv.Name.StartsWith(Prefix, StringComparison.Ordinal)).ToList();

        private static string Text(JsonElement _args, string _name) =>
            _args.ValueKind == JsonValueKind.Object && _args.TryGetProperty(_name, out JsonElement v) &&
            v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static double Number(JsonElement _args, string _name) =>
            _args.ValueKind == JsonValueKind.Object && _args.TryGetProperty(_name, out JsonElement v) &&
            v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;
    }
}
