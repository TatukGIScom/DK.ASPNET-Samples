using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.Json;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples
{
    /// <summary>
    /// Server code of the map of the Samples-API-Special/LeafletHybrid page (viewer tag attribute
    /// handler="leaflet-hybrid"), registered in Startup with AddGisViewerHandler. Leaflet moves and zooms the map of
    /// the page and the viewer draws the map of Poland for the view of Leaflet (wwwroot/js/L.TatukGIS.js), so the
    /// viewer is in Web Mercator with a transparent background. The page asks the DK for what a click hit
    /// (identify: the attributes, and the shape in WGS84 as GeoJSON, which Leaflet draws) and for the towns of the
    /// city layer, which Leaflet shows as markers of its own. Each user has a viewer of their own.
    /// </summary>
    public sealed class LeafletHybridSampleHandler : TGIS_ViewerHandler
    {
        // the coordinate system of Leaflet: latitude and longitude for its layers
        private static readonly TGIS_CSCoordinateSystem wgs84 = TGIS_CSFactory.ByEPSG(4326);

        /// <summary>
        /// Prepares the viewer for the Leaflet map: Web Mercator, a transparent background, the view free to move
        /// past the extent of the data as the Leaflet map, and a half transparent country area over the tiles.
        /// </summary>
        public override void OnLoad(TGIS_ViewerContext _context)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            gis.RestrictedDrag = false;
            gis.Color = TGIS_Color.FromARGB((uint)Color.Transparent.ToArgb());
            gis.Lock();
            gis.SetCSByEPSG(3857);
            if (gis.Get("Country area") is TGIS_Layer country)
                country.Transparency = 35;
            gis.Unlock();
        }

        /// <summary>
        /// Commands of the page: GIS.Invoke("identify", { x, y, tolerance }) with the point and the tolerance in
        /// meters of Web Mercator, and GIS.Invoke("towns").
        /// </summary>
        public override object OnCommand(TGIS_ViewerContext _context, string _name, JsonElement _args)
        {
            switch (_name)
            {
                case "identify":
                    return Identify(_context.Viewer, _args);
                case "towns":
                    return Towns(_context.Viewer);
                default:
                    return null;
            }
        }

        /// <summary>
        /// The shape of a visible layer at a point: its layer, attributes and geometry in WGS84; found false when
        /// there is none.
        /// </summary>
        private static object Identify(TGIS_ViewerWeb _gis, JsonElement _args)
        {
            double x = Number(_args, "x"), y = Number(_args, "y"), tolerance = Number(_args, "tolerance");
            if (double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(tolerance) || tolerance <= 0)
                return new { error = "Give the point and the tolerance." };

            if (_gis.Viewer.Locate(new TGIS_Point(x, y), tolerance, true) is not TGIS_Shape shp)
                return new { found = false };
            TGIS_LayerVector lv = shp.Layer;

            List<string[]> fields = new List<string[]>();
            for (int i = 0; i < lv.Fields.Count; i++)
            {
                TGIS_FieldInfo f = lv.FieldInfo(i);
                if (f.Deleted || f.Temporary)
                    continue;
                fields.Add(new[] { f.NewName, Convert.ToString(shp.GetField(f.NewName), System.Globalization.CultureInfo.InvariantCulture) });
            }

            // the shape in the coordinate system of Leaflet; GeoJSON as a JSON object of the answer
            TGIS_Shape copy = shp.CreateCopyCS(wgs84);
            using JsonDocument geometry = JsonDocument.Parse(copy.ExportToJSON());
            return new
            {
                found = true,
                layer = lv.Caption,
                uid = shp.Uid,
                fields,
                geometry = geometry.RootElement.Clone(),
            };
        }

        /// <summary>
        /// The towns of the city layer (PPPTTYPE 2): their names and their points in WGS84.
        /// </summary>
        private static object Towns(TGIS_ViewerWeb _gis)
        {
            if (_gis.Get("city1") is not TGIS_LayerVector lv)
                return Array.Empty<object>();
            List<object> towns = new List<object>();
            foreach (TGIS_Shape shp in lv.Loop(lv.Extent, "PPPTTYPE = 2"))
            {
                string name = Convert.ToString(shp.GetField("PPPTNAME"))?.Trim();
                if (string.IsNullOrEmpty(name))
                    continue;
                TGIS_Point ptg = shp.CreateCopyCS(wgs84).Centroid();
                towns.Add(new { name, lat = Math.Round(ptg.Y, 6), lng = Math.Round(ptg.X, 6) });
            }
            return towns;
        }

        private static double Number(JsonElement _args, string _name) =>
            _args.ValueKind == JsonValueKind.Object && _args.TryGetProperty(_name, out JsonElement v) &&
            v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;
    }
}
