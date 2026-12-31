using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples
{
    /// <summary>
    /// A coordinate system of the list of the Samples-API-General/Projections page.
    /// </summary>
    /// <param name="Key">key the page sends: "e" and an EPSG code, or "p" and the EPSG code of a projection</param>
    /// <param name="Group">group of the list</param>
    /// <param name="Title">text of the list</param>
    public sealed record ProjectionsSystem(string Key, string Group, string Title);

    /// <summary>
    /// Server code of the map of the Samples-API-General/Projections page (viewer tag attribute
    /// handler="projections"), registered in Startup with AddGisViewerHandler. The countries of the world and a
    /// graticule, in WGS84, are drawn in the coordinate system that the page chooses: a system of the EPSG list, or
    /// any standard projection of the DK on WGS84 in meters, centered on a meridian. The viewer projects the layers
    /// on the fly; the data stays as it is. The page asks for the system of the map and for a point in several
    /// systems. Each user has a viewer of their own.
    /// </summary>
    public sealed class ProjectionsSampleHandler : TGIS_ViewerHandler
    {
        private const string FirstKey = "Robinson"; // the projection of the first map, by its name
        private const int AutoEpsg = 7000000;       // GIS_EPSG_AUTO: the DK numbers the systems built in code from here

        // systems with an EPSG code; the projections of the DK follow
        private static readonly (int Epsg, string Title)[] epsgSystems =
        {
            (4326, "WGS 84, longitude and latitude (EPSG:4326)"),
            (3857, "Web Mercator (EPSG:3857)"),
            (3035, "ETRS89 / LAEA Europe (EPSG:3035)"),
            (2180, "ETRS89 / Poland CS92 (EPSG:2180)"),
            (32634, "WGS 84 / UTM zone 34N (EPSG:32634)"),
            (3995, "WGS 84 / Arctic Polar Stereographic (EPSG:3995)"),
            (3031, "WGS 84 / Antarctic Polar Stereographic (EPSG:3031)"),
        };

        private static readonly Lazy<List<ProjectionsSystem>> systems = new Lazy<List<ProjectionsSystem>>(ListSystems);

        // the errors of the layers in the last maps of each viewer, by layer name; given to the page once
        private static readonly ConditionalWeakTable<TGIS_ViewerWeb, ConcurrentDictionary<string, string>> errors =
            new ConditionalWeakTable<TGIS_ViewerWeb, ConcurrentDictionary<string, string>>();

        /// <summary>
        /// The coordinate systems of the page: the EPSG systems, then the standard projections of the DK (by name).
        /// </summary>
        public static IReadOnlyList<ProjectionsSystem> Systems => systems.Value;

        /// <summary>
        /// The key of the system of the first map.
        /// </summary>
        public static string FirstSystem => Systems.FirstOrDefault(s => s.Title == FirstKey)?.Key ?? Systems[0].Key;

        /// <summary>
        /// The countries and a graticule in WGS84, the map in the first system of the page.
        /// </summary>
        public override void OnLoad(TGIS_ViewerContext _context)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            gis.Close();
            gis.Color = TGIS_Color.FromRGB(255, 255, 255);
            AddOcean(gis);
            TGIS_LayerSHP world = new TGIS_LayerSHP
            {
                Path = gis.MapContentRootPath("/App_Data/WorldDCW/world.shp"),
                Name = "countries",
                Caption = "Countries",
            };
            world.Params.Area.Color = TGIS_Color.FromRGB(242, 239, 230);
            world.Params.Area.OutlineColor = TGIS_Color.FromRGB(150, 150, 150);
            gis.Add(world);
            AddGraticule(gis);

            // a layer that cannot be drawn in a system is left out of the map; without a handler of
            // PaintExceptionEvent its error stops the whole map
            if (!errors.TryGetValue(gis, out _) && gis.Viewer.GetViewer() is TGIS_Viewer viewer)
            {
                ConcurrentDictionary<string, string> found = errors.GetValue(gis, _ => new ConcurrentDictionary<string, string>());
                viewer.PaintExceptionEvent += (_sender, _e) =>
                    found[_e.Exception.Layer ?? ""] = _e.Exception.ExceptionMessage;
            }

            SetSystem(gis, FirstSystem, 0);
        }

        /// <summary>
        /// Commands of the page (GIS.Invoke):
        /// "system" { key, meridian }: the map in a system of the list (meridian: the central meridian in degrees for
        /// a projection of the DK), zoomed to its area of use or to the world;
        /// "info": the system of the map and the errors of the layers in the last maps;
        /// "point" { x, y }: a point of the map in degrees of WGS84 and in other systems.
        /// Each answers { error } when it cannot be done.
        /// </summary>
        public override object OnCommand(TGIS_ViewerContext _context, string _name, JsonElement _args)
        {
            try
            {
                switch (_name)
                {
                    case "system":
                        return ChangeSystem(_context, _args);
                    case "info":
                        return Info(_context.Viewer);
                    case "point":
                        return Point(_context.Viewer, _args);
                    default:
                        return null;
                }
            }
            catch (Exception e)
            {
                return new { error = e.Message };
            }
        }

        private static object ChangeSystem(TGIS_ViewerContext _context, JsonElement _args)
        {
            string key = Text(_args, "key");
            if (Systems.All(s => s.Key != key))
                return new { error = "Unknown coordinate system." };
            double meridian = Number(_args, "meridian");
            if (double.IsNaN(meridian))
                meridian = 0;
            if (meridian < -180 || meridian > 180)
                return new { error = "The central meridian is -180 to 180 degrees." };
            // whole degrees: the DK keeps each system built in code, one for each projection and meridian
            meridian = Math.Round(meridian);

            TGIS_ViewerWeb gis = _context.Viewer;
            TGIS_CSCoordinateSystem old = gis.CS;
            TGIS_Extent oldExtent = gis.VisibleExtent;
            try
            {
                SetSystem(gis, key, meridian);
            }
            catch (Exception e)
            {
                // the map stays in the system it had
                gis.CS = old;
                gis.VisibleExtent = oldExtent;
                return new { error = "The map cannot be shown in this system: " + e.Message };
            }
            _context.Redraw = true;
            return Info(gis);
        }

        /// <summary>
        /// The map in a system of the list: an EPSG system zoomed to its area of use, a projection of the DK
        /// (WGS84, meters, the default parameters of the projection and the central meridian) to the world.
        /// </summary>
        private static void SetSystem(TGIS_ViewerWeb _gis, string _key, double _meridian)
        {
            int epsg = int.Parse(_key.Substring(1), System.Globalization.CultureInfo.InvariantCulture);
            TGIS_CSCoordinateSystem cs;
            if (_key[0] == 'e')
                cs = TGIS_CSFactory.ByEPSG(epsg);
            else
            {
                TGIS_CSProjAbstract projection = TGIS_Utils.CSProjList.ByEPSG(epsg);
                TGIS_CSProjParameters parameters = TGIS_Utils.CSProjectedCoordinateSystemList.DefaultParams(epsg);
                parameters.CentralMeridian = _meridian * Math.PI / 180; // radians
                parameters.LongitudeOfCenter = _meridian * Math.PI / 180;
                // EPSG -1: no EPSG code; Prepare gives the system of the DK with these parameters (an EPSG system
                // when one matches) or adds one, numbered from GIS_EPSG_AUTO
                cs = TGIS_Utils.CSProjectedCoordinateSystemList.Prepare(-1, "WGS_84_" + projection.WKT, 4326,
                                                                        TGIS_Utils.CSUnitsList.ByWKT("Meter").EPSG,
                                                                        epsg, parameters);
            }

            _gis.Lock();
            try
            {
                _gis.CS = cs;
                TGIS_Extent usage = cs.UsageExtent;
                if (_key[0] == 'e' && epsg != 4326 && epsg != 3857 && usage.XMax > usage.XMin && usage.YMax > usage.YMin)
                    _gis.VisibleExtent = usage;
                else
                    _gis.FullExtent();
            }
            finally
            {
                _gis.Unlock();
            }
        }

        private static object Info(TGIS_ViewerWeb _gis)
        {
            TGIS_CSCoordinateSystem cs = _gis.CS;
            Dictionary<string, string> last = new Dictionary<string, string>();
            if (errors.TryGetValue(_gis, out ConcurrentDictionary<string, string> found))
                foreach (string name in found.Keys.ToList())
                    if (found.TryRemove(name, out string reason))
                        last[name] = reason;
            string units = cs is TGIS_CSProjectedCoordinateSystem p ? p.Units.WKT :
                           cs is TGIS_CSGeographicCoordinateSystem ? "degree" : "";
            TGIS_Extent area = cs.UsageExtentWGS; // radians
            return new
            {
                name = cs.WKT,
                epsg = cs.EPSG,
                custom = cs.EPSG >= AutoEpsg,
                units,
                area = area.XMax > area.XMin ? new[] { Degrees(area.XMin), Degrees(area.YMin), Degrees(area.XMax), Degrees(area.YMax) } : null,
                wkt = cs.PrettyWKT,
                errors = last.Select(e => new { layer = e.Key, error = e.Value }).ToList(),
            };
        }

        /// <summary>
        /// A point of the map: in degrees of WGS84, in the system of the map, in Web Mercator, in the UTM zone of
        /// the point and in two systems of Europe; a system says when the point is out of its area of use.
        /// </summary>
        private static object Point(TGIS_ViewerWeb _gis, JsonElement _args)
        {
            double x = Number(_args, "x"), y = Number(_args, "y");
            if (double.IsNaN(x) || double.IsNaN(y))
                return new { error = "Give the point." };
            TGIS_CSCoordinateSystem cs = _gis.CS;
            TGIS_Point wgs = cs.ToWGS(new TGIS_Point(x, y)); // radians
            if (Math.Abs(wgs.X) > 10 || Math.Abs(wgs.Y) > 10)
                return new { error = "The point is out of the area that the system of the map projects." };
            double lon = wgs.X * 180 / Math.PI, lat = wgs.Y * 180 / Math.PI;

            int zone = Math.Min(60, (int)Math.Floor((lon + 180) / 6) + 1);
            List<object> rows = new List<object>
            {
                Row("map: " + cs.WKT, cs.EPSG, x, y, true),
            };
            foreach (int epsg in new[] { 3857, (lat >= 0 ? 32600 : 32700) + zone, 3035, 2180 })
            {
                TGIS_CSCoordinateSystem other = TGIS_CSFactory.ByEPSG(epsg);
                TGIS_Extent area = other.UsageExtentWGS; // radians, as the point
                bool inside = area.XMax <= area.XMin ||
                              (wgs.X >= area.XMin && wgs.X <= area.XMax && wgs.Y >= area.YMin && wgs.Y <= area.YMax);
                TGIS_Point ptg = other.FromWGS(wgs);
                rows.Add(Row(other.WKT, epsg, ptg.X, ptg.Y, inside && Math.Abs(ptg.X) < 1e20));
            }
            return new { lon = Round(lon, 7), lat = Round(lat, 7), systems = rows };
        }

        private static object Row(string _name, int _epsg, double _x, double _y, bool _inside) =>
            new { name = _name, epsg = _epsg, x = _inside ? Round(_x, 3) : (double?)null, y = _inside ? Round(_y, 3) : (double?)null };

        /// <summary>
        /// The EPSG systems of the list and the standard projections of the DK, by name.
        /// </summary>
        private static List<ProjectionsSystem> ListSystems()
        {
            List<ProjectionsSystem> list = epsgSystems
                .Select(s => new ProjectionsSystem("e" + s.Epsg, "EPSG systems", s.Title)).ToList();
            List<ProjectionsSystem> projections = new List<ProjectionsSystem>();
            for (int i = 0; i < TGIS_Utils.CSProjList.Count(); i++)
            {
                TGIS_CSProjAbstract projection = TGIS_Utils.CSProjList[i];
                if (projection.IsStandard)
                    projections.Add(new ProjectionsSystem("p" + projection.EPSG, "Projections of the DK on WGS 84",
                                                          projection.WKT.Replace('_', ' ')));
            }
            list.AddRange(projections.OrderBy(p => p.Title, StringComparer.OrdinalIgnoreCase));
            return list;
        }

        /// <summary>
        /// The world as an area, the sea under the countries: the edge of the world in steps of one degree, so that
        /// it bends with the projection. A layer in memory gets its shapes after it is added to the viewer.
        /// </summary>
        private static void AddOcean(TGIS_ViewerWeb _gis)
        {
            TGIS_LayerVector lv = new TGIS_LayerVector { Name = "ocean", Caption = "Ocean", UseConfig = false };
            lv.SetCSByEPSG(4326);
            lv.Params.Area.Color = TGIS_Color.FromRGB(214, 230, 242);
            lv.Params.Area.OutlineColor = TGIS_Color.FromRGB(120, 140, 160);
            _gis.Add(lv);
            TGIS_Shape shp = lv.CreateShape(TGIS_ShapeType.Polygon);
            shp.Lock(TGIS_Lock.Extent);
            shp.AddPart();
            for (int lon = -180; lon <= 180; lon++)
                shp.AddPoint(new TGIS_Point(lon, -90));
            for (int lat = -89; lat <= 90; lat++)
                shp.AddPoint(new TGIS_Point(180, lat));
            for (int lon = 179; lon >= -180; lon--)
                shp.AddPoint(new TGIS_Point(lon, 90));
            for (int lat = 89; lat > -90; lat--)
                shp.AddPoint(new TGIS_Point(-180, lat));
            shp.Unlock();
            lv.RecalcExtent();
        }

        /// <summary>
        /// Meridians and parallels every 15 degrees, as lines of one-degree steps.
        /// </summary>
        private static void AddGraticule(TGIS_ViewerWeb _gis)
        {
            TGIS_LayerVector lv = new TGIS_LayerVector { Name = "graticule", Caption = "Graticule (15 degrees)", UseConfig = false };
            lv.SetCSByEPSG(4326);
            lv.Params.Line.Color = TGIS_Color.FromRGB(150, 170, 190);
            lv.Params.Line.WidthAsText = "SIZE:0.5pt";
            _gis.Add(lv);
            for (int lon = -180; lon <= 180; lon += 15)
            {
                TGIS_Shape shp = lv.CreateShape(TGIS_ShapeType.Arc);
                shp.Lock(TGIS_Lock.Extent);
                shp.AddPart();
                for (int lat = -90; lat <= 90; lat++)
                    shp.AddPoint(new TGIS_Point(lon, lat));
                shp.Unlock();
            }
            for (int lat = -75; lat <= 75; lat += 15)
            {
                TGIS_Shape shp = lv.CreateShape(TGIS_ShapeType.Arc);
                shp.Lock(TGIS_Lock.Extent);
                shp.AddPart();
                for (int lon = -180; lon <= 180; lon++)
                    shp.AddPoint(new TGIS_Point(lon, lat));
                shp.Unlock();
            }
            lv.RecalcExtent();
        }

        private static double Round(double _v, int _digits) => Math.Round(_v, _digits);

        private static double Degrees(double _radians) => Math.Round(_radians * 180 / Math.PI, 2);

        private static string Text(JsonElement _args, string _name) =>
            _args.ValueKind == JsonValueKind.Object && _args.TryGetProperty(_name, out JsonElement v) &&
            v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static double Number(JsonElement _args, string _name) =>
            _args.ValueKind == JsonValueKind.Object && _args.TryGetProperty(_name, out JsonElement v) &&
            v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;
    }
}
