using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples
{
    /// <summary>
    /// Server code of the map of the Samples-API-General/Classification page (viewer tag attribute
    /// handler="classification"), registered in Startup with AddGisViewerHandler. The page asks for the fields of
    /// the counties and the color ramps, then classifies the layer by a field: TGIS_ClassificationFactory makes the
    /// classifier, Classify sets the params sections of the layer, and the map and its legend show the classes. The
    /// statistics of the field (TGIS_LayerAbstract.Statistics) come with the answer. Each user has a viewer of
    /// their own, so a classification changes only their map.
    /// </summary>
    public sealed class ClassificationSampleHandler : TGIS_ViewerHandler
    {
        // the methods the page offers
        private static readonly TGIS_ClassificationMethod[] methods =
        {
            TGIS_ClassificationMethod.NaturalBreaks, TGIS_ClassificationMethod.EqualInterval,
            TGIS_ClassificationMethod.Quantile, TGIS_ClassificationMethod.GeometricalInterval,
            TGIS_ClassificationMethod.StandardDeviation, TGIS_ClassificationMethod.KMeans,
            TGIS_ClassificationMethod.Unique,
        };

        /// <summary>
        /// Commands of the page: GIS.Invoke("fields"), GIS.Invoke("classify", { field, method, classes, ramp,
        /// reverse }), GIS.Invoke("reset").
        /// </summary>
        public override object OnCommand(TGIS_ViewerContext _context, string _name, JsonElement _args)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            if (gis.Viewer.Items.Count == 0 || gis.Viewer.Items[0] is not TGIS_LayerVector lv)
                return null;

            switch (_name)
            {
                case "fields":
                    return new
                    {
                        layer = lv.Caption,
                        fields = Fields(lv).Select(f => new { name = f.Name, numeric = IsNumeric(f.FieldType) }).ToArray(),
                        methods = methods.Select(m => m.ToString()).ToArray(),
                        ramps = Enumerable.Range(0, TGIS_Utils.GisColorRampList.Count)
                                          .Select(i => TGIS_Utils.GisColorRampList[i].Name).ToArray(),
                    };
                case "classify":
                    return Classify(_context, lv, _args);
                case "reset":
                    lv.ParamsList.ClearAndSetDefaults();
                    _context.Redraw = true; // the page gets the map and the legend without the classes
                    return true;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Classifies the layer by a field of the page and answers the statistics of the field.
        /// </summary>
        private static object Classify(TGIS_ViewerContext _context, TGIS_LayerVector _layer, JsonElement _args)
        {
            if (_args.ValueKind != JsonValueKind.Object)
                return new { error = "No classification asked for." };
            string field = Text(_args, "field");
            TGIS_FieldInfo info = Fields(_layer).FirstOrDefault(f => string.Equals(f.Name, field, StringComparison.OrdinalIgnoreCase));
            if (info == null)
                return new { error = "The layer has no field " + field + "." };
            if (!Enum.TryParse(Text(_args, "method"), out TGIS_ClassificationMethod method) || !methods.Contains(method))
                return new { error = "Choose one of the methods." };
            if (method != TGIS_ClassificationMethod.Unique && !IsNumeric(info.FieldType))
                return new { error = "A text field is classified by its unique values." };
            int classes = _args.TryGetProperty("classes", out JsonElement c) && c.TryGetInt32(out int n) ? Math.Clamp(n, 2, 10) : 5;

            TGIS_ClassificationAbstract classifier = TGIS_ClassificationFactory.CreateClassifier(_layer);
            classifier.Target = info.Name;
            classifier.Method = method;
            classifier.NumClasses = classes;
            classifier.Interval = 1;          // standard deviation: one deviation a class
            classifier.ShowLegend = true;     // the legend shows the classes
            classifier.ForceStatisticsCalculation = true;
            string ramp = Text(_args, "ramp");
            if (ramp != "")
            {
                classifier.ColorRampName = ramp;
                if (classifier.ColorRamp != null)
                    classifier.ColorRamp.DefaultReverse = _args.TryGetProperty("reverse", out JsonElement r) &&
                                                          r.ValueKind == JsonValueKind.True;
            }
            else
            {
                classifier.StartColor = TGIS_Color.FromRGB(255, 255, 204);
                classifier.EndColor = TGIS_Color.FromRGB(189, 0, 38);
            }
            if (!classifier.Classify())
                return new { error = "The field " + info.Name + " gives no classes." };
            _context.Redraw = true; // the page gets the map and the legend with the classes

            return new { field = info.Name, method = method.ToString(), classes = classifier.NumClasses, statistics = Statistics(_layer, info) };
        }

        /// <summary>
        /// The statistics of a field: count, and for a number min, max, mean, median, standard deviation, sum.
        /// </summary>
        private static object Statistics(TGIS_LayerVector _layer, TGIS_FieldInfo _field)
        {
            _layer.Statistics.Add(_field.Name);
            _layer.Statistics.Calculate();
            TGIS_StatisticsResult r = _layer.Statistics.Get(_field.Name);
            if (!IsNumeric(_field.FieldType))
                return new { count = r.Count.Value, unique = r.Variety.Value };
            return new
            {
                count = r.Count.Value,
                min = r.Min.Value,
                max = r.Max.Value,
                mean = r.Average.Value,
                median = r.Median.Value,
                deviation = r.StandardDeviation.Value,
                sum = r.Sum.Value,
            };
        }

        /// <summary>
        /// The fields of the layer the page may classify by.
        /// </summary>
        private static IEnumerable<TGIS_FieldInfo> Fields(TGIS_LayerVector _layer)
        {
            for (int i = 0; i < _layer.Fields.Count; i++)
            {
                TGIS_FieldInfo f = _layer.FieldInfo(i);
                if (!f.Deleted && !f.Temporary && (IsNumeric(f.FieldType) || f.FieldType == TGIS_FieldType.String))
                    yield return f;
            }
        }

        private static bool IsNumeric(TGIS_FieldType _type) =>
            _type == TGIS_FieldType.Number || _type == TGIS_FieldType.Float;

        private static string Text(JsonElement _args, string _name) =>
            _args.TryGetProperty(_name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
    }
}
