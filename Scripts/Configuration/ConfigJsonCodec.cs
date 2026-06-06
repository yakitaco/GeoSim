using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GeoSim.Geography;

namespace GeoSim.Configuration
{
    /// <summary>
    /// Reads and writes the configuration JSON schema without external packages.
    /// </summary>
    public sealed class ConfigJsonCodec : IConfigJsonCodec
    {
        private readonly GeoSimDefaultConfig _defaults;

        /// <summary>Initializes the codec.</summary>
        /// <param name="defaults">Factory used to fill omitted values.</param>
        public ConfigJsonCodec(GeoSimDefaultConfig defaults)
        {
            _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
        }

        /// <inheritdoc />
        public GeoSimConfig Deserialize(string jsonText, out IReadOnlyList<string> unknownKeys)
        {
            ConfigDecodeResult result = DeserializeDetailed(jsonText);
            unknownKeys = result.UnknownKeys;
            return result.Config;
        }

        /// <inheritdoc />
        public string Serialize(GeoSimConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (config.General == null
                || config.Simulation == null
                || config.Geography == null
                || config.Geography.ReferenceOrigin == null
                || config.Rendering == null)
            {
                throw new ArgumentException("All configuration sections and the reference origin are required.", nameof(config));
            }

            var builder = new StringBuilder(512);
            builder.Append("{\"schemaVersion\":");
            builder.Append(config.SchemaVersion.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"general\":{\"masterSeed\":\"");
            builder.Append(config.General.MasterSeed.ToString("X16", CultureInfo.InvariantCulture));
            builder.Append("\",\"minimumLogLevel\":");
            AppendJsonString(builder, config.General.MinimumLogLevel);
            builder.Append("},\"simulation\":{\"fixedTickSeconds\":");
            AppendNumber(builder, config.Simulation.FixedTickSeconds);
            builder.Append(",\"initialTimeScale\":");
            AppendNumber(builder, config.Simulation.InitialTimeScale);
            builder.Append(",\"minimumTimeScale\":");
            AppendNumber(builder, config.Simulation.MinimumTimeScale);
            builder.Append(",\"maximumTimeScale\":");
            AppendNumber(builder, config.Simulation.MaximumTimeScale);
            builder.Append(",\"maximumTicksPerFrame\":");
            builder.Append(config.Simulation.MaximumTicksPerFrame.ToString(CultureInfo.InvariantCulture));
            builder.Append(",\"startPaused\":");
            builder.Append(config.Simulation.StartPaused ? "true" : "false");
            builder.Append("},\"geography\":{\"referenceOrigin\":{\"latitudeDegrees\":");
            AppendNumber(builder, config.Geography.ReferenceOrigin.LatitudeDegrees);
            builder.Append(",\"longitudeDegrees\":");
            AppendNumber(builder, config.Geography.ReferenceOrigin.LongitudeDegrees);
            builder.Append(",\"ellipsoidalHeightMeters\":");
            AppendNumber(builder, config.Geography.ReferenceOrigin.EllipsoidalHeightMeters);
            builder.Append("}},\"rendering\":{\"metersPerUnityUnit\":");
            AppendNumber(builder, config.Rendering.MetersPerUnityUnit);
            builder.Append(",\"createCameraIfMissing\":");
            builder.Append(config.Rendering.CreateCameraIfMissing ? "true" : "false");
            builder.Append(",\"createDirectionalLightIfMissing\":");
            builder.Append(config.Rendering.CreateDirectionalLightIfMissing ? "true" : "false");
            builder.Append(",\"createBootstrapFloor\":");
            builder.Append(config.Rendering.CreateBootstrapFloor ? "true" : "false");
            builder.Append(",\"bootstrapFloorSizeMeters\":");
            AppendNumber(builder, config.Rendering.BootstrapFloorSizeMeters);
            builder.Append("}}");
            return builder.ToString();
        }

        internal ConfigDecodeResult DeserializeDetailed(string jsonText)
        {
            if (jsonText == null)
            {
                throw new ArgumentNullException(nameof(jsonText));
            }

            JsonNode root = new JsonParser(jsonText).Parse();
            if (root.Kind != JsonKind.Object)
            {
                throw new FormatException("The configuration root must be a JSON object.");
            }

            GeoSimConfig config = _defaults.CreateDefaults();
            var issues = new List<ConfigIssue>();
            var unknownKeys = new List<string>();
            CollectUnknown(root, string.Empty, RootKeys, unknownKeys, issues);

            JsonNode schemaNode;
            if (root.ObjectValue.TryGetValue("schemaVersion", out schemaNode))
            {
                int schemaVersion;
                if (TryReadInt(schemaNode, out schemaVersion))
                {
                    config.SchemaVersion = schemaVersion;
                }
                else
                {
                    issues.Add(Issue("schemaVersion", "config.value.invalidType", "Schema version must be an integer."));
                }
            }
            else
            {
                issues.Add(Issue("schemaVersion", "config.value.missing", "Schema version was replaced with its default."));
            }

            config.General = ReadGeneral(root, config.General, issues);
            config.Simulation = ReadSimulation(root, config.Simulation, issues);
            config.Geography = ReadGeography(root, config.Geography, issues);
            config.Rendering = ReadRendering(root, config.Rendering, issues);
            return new ConfigDecodeResult(config, unknownKeys.AsReadOnly(), issues.AsReadOnly());
        }

        private static GeneralConfig ReadGeneral(JsonNode root, GeneralConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section = ReadSection(root, "general", "general", GeneralKeys, issues);
            if (section == null)
            {
                return defaults;
            }

            ulong seed = defaults.MasterSeed;
            string seedText;
            if (TryReadString(section, "masterSeed", out seedText))
            {
                if (seedText.Length != 16 || !ulong.TryParse(seedText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out seed))
                {
                    issues.Add(Issue("general.masterSeed", "config.value.invalid", "Master seed must contain exactly 16 hexadecimal digits."));
                    seed = defaults.MasterSeed;
                }
            }
            else
            {
                AddMissingOrTypeIssue(section, "masterSeed", "general.masterSeed", "Master seed", issues);
            }

            string logLevel = defaults.MinimumLogLevel;
            if (!TryReadString(section, "minimumLogLevel", out logLevel))
            {
                AddMissingOrTypeIssue(section, "minimumLogLevel", "general.minimumLogLevel", "Minimum log level", issues);
                logLevel = defaults.MinimumLogLevel;
            }

            return new GeneralConfig { MasterSeed = seed, MinimumLogLevel = logLevel };
        }

        private static SimulationConfig ReadSimulation(JsonNode root, SimulationConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section = ReadSection(root, "simulation", "simulation", SimulationKeys, issues);
            if (section == null)
            {
                return defaults;
            }

            var result = new SimulationConfig
            {
                FixedTickSeconds = ReadDouble(section, "fixedTickSeconds", "simulation.fixedTickSeconds", defaults.FixedTickSeconds, issues),
                InitialTimeScale = ReadDouble(section, "initialTimeScale", "simulation.initialTimeScale", defaults.InitialTimeScale, issues),
                MinimumTimeScale = ReadDouble(section, "minimumTimeScale", "simulation.minimumTimeScale", defaults.MinimumTimeScale, issues),
                MaximumTimeScale = ReadDouble(section, "maximumTimeScale", "simulation.maximumTimeScale", defaults.MaximumTimeScale, issues),
                MaximumTicksPerFrame = ReadInt(section, "maximumTicksPerFrame", "simulation.maximumTicksPerFrame", defaults.MaximumTicksPerFrame, issues),
                StartPaused = ReadBoolean(section, "startPaused", "simulation.startPaused", defaults.StartPaused, issues)
            };
            return result;
        }

        private static GeographyConfig ReadGeography(JsonNode root, GeographyConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section = ReadSection(root, "geography", "geography", GeographyKeys, issues);
            if (section == null)
            {
                return defaults;
            }

            JsonNode origin;
            if (!section.ObjectValue.TryGetValue("referenceOrigin", out origin) || origin.Kind != JsonKind.Object)
            {
                issues.Add(Issue("geography.referenceOrigin", "config.value.invalid", "Reference origin was replaced with its default."));
                return defaults;
            }

            CollectUnknown(origin, "geography.referenceOrigin", OriginKeys, null, issues);
            double latitude = ReadDouble(origin, "latitudeDegrees", "geography.referenceOrigin.latitudeDegrees", defaults.ReferenceOrigin.LatitudeDegrees, issues);
            double longitude = ReadDouble(origin, "longitudeDegrees", "geography.referenceOrigin.longitudeDegrees", defaults.ReferenceOrigin.LongitudeDegrees, issues);
            double height = ReadDouble(origin, "ellipsoidalHeightMeters", "geography.referenceOrigin.ellipsoidalHeightMeters", defaults.ReferenceOrigin.EllipsoidalHeightMeters, issues);

            try
            {
                return new GeographyConfig { ReferenceOrigin = new GeoCoordinate(latitude, longitude, height) };
            }
            catch (ArgumentException exception)
            {
                issues.Add(Issue("geography.referenceOrigin", "config.value.outOfRange", exception.Message));
                return defaults;
            }
        }

        private static RenderingConfig ReadRendering(JsonNode root, RenderingConfig defaults, IList<ConfigIssue> issues)
        {
            JsonNode section = ReadSection(root, "rendering", "rendering", RenderingKeys, issues);
            if (section == null)
            {
                return defaults;
            }

            return new RenderingConfig
            {
                MetersPerUnityUnit = ReadDouble(section, "metersPerUnityUnit", "rendering.metersPerUnityUnit", defaults.MetersPerUnityUnit, issues),
                CreateCameraIfMissing = ReadBoolean(section, "createCameraIfMissing", "rendering.createCameraIfMissing", defaults.CreateCameraIfMissing, issues),
                CreateDirectionalLightIfMissing = ReadBoolean(section, "createDirectionalLightIfMissing", "rendering.createDirectionalLightIfMissing", defaults.CreateDirectionalLightIfMissing, issues),
                CreateBootstrapFloor = ReadBoolean(section, "createBootstrapFloor", "rendering.createBootstrapFloor", defaults.CreateBootstrapFloor, issues),
                BootstrapFloorSizeMeters = ReadDouble(section, "bootstrapFloorSizeMeters", "rendering.bootstrapFloorSizeMeters", defaults.BootstrapFloorSizeMeters, issues)
            };
        }

        private static JsonNode ReadSection(
            JsonNode root,
            string key,
            string path,
            ISet<string> allowedKeys,
            IList<ConfigIssue> issues)
        {
            JsonNode section;
            if (!root.ObjectValue.TryGetValue(key, out section))
            {
                issues.Add(Issue(path, "config.section.missing", "The section was replaced with defaults."));
                return null;
            }

            if (section.Kind != JsonKind.Object)
            {
                issues.Add(Issue(path, "config.section.invalid", "The section must be a JSON object and was replaced with defaults."));
                return null;
            }

            CollectUnknown(section, path, allowedKeys, null, issues);
            return section;
        }

        private static double ReadDouble(JsonNode section, string key, string path, double defaultValue, IList<ConfigIssue> issues)
        {
            JsonNode value;
            double result;
            if (!section.ObjectValue.TryGetValue(key, out value))
            {
                issues.Add(Issue(path, "config.value.missing", "The value was replaced with its default."));
                return defaultValue;
            }

            if (value.Kind != JsonKind.Number || !double.TryParse(value.ScalarValue, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                || double.IsNaN(result) || double.IsInfinity(result))
            {
                issues.Add(Issue(path, "config.value.invalidType", "The value must be a finite JSON number and was replaced with its default."));
                return defaultValue;
            }

            return result;
        }

        private static int ReadInt(JsonNode section, string key, string path, int defaultValue, IList<ConfigIssue> issues)
        {
            JsonNode value;
            int result;
            if (!section.ObjectValue.TryGetValue(key, out value))
            {
                issues.Add(Issue(path, "config.value.missing", "The value was replaced with its default."));
                return defaultValue;
            }

            if (!TryReadInt(value, out result))
            {
                issues.Add(Issue(path, "config.value.invalidType", "The value must be an integer and was replaced with its default."));
                return defaultValue;
            }

            return result;
        }

        private static bool ReadBoolean(JsonNode section, string key, string path, bool defaultValue, IList<ConfigIssue> issues)
        {
            JsonNode value;
            if (!section.ObjectValue.TryGetValue(key, out value))
            {
                issues.Add(Issue(path, "config.value.missing", "The value was replaced with its default."));
                return defaultValue;
            }

            if (value.Kind != JsonKind.Boolean)
            {
                issues.Add(Issue(path, "config.value.invalidType", "The value must be a boolean and was replaced with its default."));
                return defaultValue;
            }

            return value.BooleanValue;
        }

        private static bool TryReadString(JsonNode section, string key, out string value)
        {
            JsonNode node;
            if (section.ObjectValue.TryGetValue(key, out node) && node.Kind == JsonKind.String)
            {
                value = node.ScalarValue;
                return true;
            }

            value = null;
            return false;
        }

        private static bool TryReadInt(JsonNode node, out int value)
        {
            value = 0;
            return node.Kind == JsonKind.Number
                && int.TryParse(node.ScalarValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static void AddMissingOrTypeIssue(JsonNode section, string key, string path, string label, IList<ConfigIssue> issues)
        {
            JsonNode ignored;
            bool exists = section.ObjectValue.TryGetValue(key, out ignored);
            issues.Add(Issue(
                path,
                exists ? "config.value.invalidType" : "config.value.missing",
                label + (exists ? " must be a string." : " was replaced with its default.")));
        }

        private static void CollectUnknown(
            JsonNode node,
            string prefix,
            ISet<string> accepted,
            IList<string> unknownKeys,
            IList<ConfigIssue> issues)
        {
            foreach (KeyValuePair<string, JsonNode> entry in node.ObjectValue)
            {
                if (!accepted.Contains(entry.Key))
                {
                    string path = string.IsNullOrEmpty(prefix) ? entry.Key : prefix + "." + entry.Key;
                    if (unknownKeys != null)
                    {
                        unknownKeys.Add(path);
                    }

                    issues.Add(Issue(path, "config.key.unknown", "Unknown configuration key was ignored."));
                }
            }
        }

        private static ConfigIssue Issue(string path, string code, string message)
        {
            return new ConfigIssue(path, code, ConfigIssueSeverity.Warning, message);
        }

        private static void AppendNumber(StringBuilder builder, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "JSON numbers must be finite.");
            }

            builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void AppendJsonString(StringBuilder builder, string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            builder.Append('"');
            foreach (char character in value)
            {
                switch (character)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (character < 0x20)
                        {
                            builder.Append("\\u");
                            builder.Append(((int)character).ToString("X4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(character);
                        }

                        break;
                }
            }

            builder.Append('"');
        }

        private static readonly HashSet<string> RootKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "schemaVersion", "general", "simulation", "geography", "rendering"
        };
        private static readonly HashSet<string> GeneralKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "masterSeed", "minimumLogLevel"
        };
        private static readonly HashSet<string> SimulationKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "fixedTickSeconds", "initialTimeScale", "minimumTimeScale", "maximumTimeScale", "maximumTicksPerFrame", "startPaused"
        };
        private static readonly HashSet<string> GeographyKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "referenceOrigin"
        };
        private static readonly HashSet<string> OriginKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "latitudeDegrees", "longitudeDegrees", "ellipsoidalHeightMeters"
        };
        private static readonly HashSet<string> RenderingKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "metersPerUnityUnit", "createCameraIfMissing", "createDirectionalLightIfMissing", "createBootstrapFloor", "bootstrapFloorSizeMeters"
        };

        internal sealed class ConfigDecodeResult
        {
            public ConfigDecodeResult(GeoSimConfig config, IReadOnlyList<string> unknownKeys, IReadOnlyList<ConfigIssue> issues)
            {
                Config = config;
                UnknownKeys = unknownKeys;
                Issues = issues;
            }

            public GeoSimConfig Config { get; }
            public IReadOnlyList<string> UnknownKeys { get; }
            public IReadOnlyList<ConfigIssue> Issues { get; }
        }

        private enum JsonKind
        {
            Object,
            Array,
            String,
            Number,
            Boolean,
            Null
        }

        private sealed class JsonNode
        {
            public JsonKind Kind { get; private set; }
            public Dictionary<string, JsonNode> ObjectValue { get; private set; }
            public string ScalarValue { get; private set; }
            public bool BooleanValue { get; private set; }

            public static JsonNode Object(Dictionary<string, JsonNode> value)
            {
                return new JsonNode { Kind = JsonKind.Object, ObjectValue = value };
            }

            public static JsonNode Array()
            {
                return new JsonNode { Kind = JsonKind.Array };
            }

            public static JsonNode Scalar(JsonKind kind, string value, bool booleanValue = false)
            {
                return new JsonNode { Kind = kind, ScalarValue = value, BooleanValue = booleanValue };
            }
        }

        private sealed class JsonParser
        {
            private readonly string _text;
            private int _position;

            public JsonParser(string text)
            {
                _text = text;
            }

            public JsonNode Parse()
            {
                SkipWhitespace();
                JsonNode value = ParseValue(0);
                SkipWhitespace();
                if (_position != _text.Length)
                {
                    throw Error("Unexpected content after the JSON value.");
                }

                return value;
            }

            private JsonNode ParseValue(int depth)
            {
                if (depth > 64 || _position >= _text.Length)
                {
                    throw Error("JSON nesting is too deep or the document is incomplete.");
                }

                char character = _text[_position];
                if (character == '{') return ParseObject(depth + 1);
                if (character == '[') return ParseArray(depth + 1);
                if (character == '"') return JsonNode.Scalar(JsonKind.String, ParseString());
                if (character == 't') { ExpectKeyword("true"); return JsonNode.Scalar(JsonKind.Boolean, null, true); }
                if (character == 'f') { ExpectKeyword("false"); return JsonNode.Scalar(JsonKind.Boolean, null, false); }
                if (character == 'n') { ExpectKeyword("null"); return JsonNode.Scalar(JsonKind.Null, null); }
                return ParseNumber();
            }

            private JsonNode ParseObject(int depth)
            {
                _position++;
                SkipWhitespace();
                var values = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
                if (TryConsume('}'))
                {
                    return JsonNode.Object(values);
                }

                while (true)
                {
                    SkipWhitespace();
                    if (_position >= _text.Length || _text[_position] != '"')
                    {
                        throw Error("Expected an object property name.");
                    }

                    string key = ParseString();
                    SkipWhitespace();
                    Expect(':');
                    SkipWhitespace();
                    JsonNode value = ParseValue(depth);
                    if (values.ContainsKey(key))
                    {
                        throw Error("Duplicate JSON object property.");
                    }

                    values.Add(key, value);
                    SkipWhitespace();
                    if (TryConsume('}'))
                    {
                        return JsonNode.Object(values);
                    }

                    Expect(',');
                }
            }

            private JsonNode ParseArray(int depth)
            {
                _position++;
                SkipWhitespace();
                if (TryConsume(']'))
                {
                    return JsonNode.Array();
                }

                while (true)
                {
                    SkipWhitespace();
                    ParseValue(depth);
                    SkipWhitespace();
                    if (TryConsume(']'))
                    {
                        return JsonNode.Array();
                    }

                    Expect(',');
                }
            }

            private JsonNode ParseNumber()
            {
                int start = _position;
                if (TryConsume('-') && _position >= _text.Length)
                {
                    throw Error("Incomplete number.");
                }

                if (TryConsume('0'))
                {
                    if (_position < _text.Length && char.IsDigit(_text[_position]))
                    {
                        throw Error("Leading zeroes are not valid JSON numbers.");
                    }
                }
                else
                {
                    ConsumeDigits(true);
                }

                if (TryConsume('.'))
                {
                    ConsumeDigits(true);
                }

                if (TryConsume('e') || TryConsume('E'))
                {
                    if (!TryConsume('+')) TryConsume('-');
                    ConsumeDigits(true);
                }

                if (_position == start)
                {
                    throw Error("Expected a JSON value.");
                }

                string number = _text.Substring(start, _position - start);
                double parsed;
                if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                    || double.IsNaN(parsed) || double.IsInfinity(parsed))
                {
                    throw Error("JSON number is outside the supported finite range.");
                }

                return JsonNode.Scalar(JsonKind.Number, number);
            }

            private string ParseString()
            {
                Expect('"');
                var builder = new StringBuilder();
                while (_position < _text.Length)
                {
                    char character = _text[_position++];
                    if (character == '"')
                    {
                        return builder.ToString();
                    }

                    if (character < 0x20)
                    {
                        throw Error("Unescaped control character in JSON string.");
                    }

                    if (character != '\\')
                    {
                        builder.Append(character);
                        continue;
                    }

                    if (_position >= _text.Length)
                    {
                        throw Error("Incomplete JSON escape sequence.");
                    }

                    char escape = _text[_position++];
                    switch (escape)
                    {
                        case '"': builder.Append('"'); break;
                        case '\\': builder.Append('\\'); break;
                        case '/': builder.Append('/'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'u': builder.Append(ParseUnicodeEscape()); break;
                        default: throw Error("Invalid JSON escape sequence.");
                    }
                }

                throw Error("Unterminated JSON string.");
            }

            private char ParseUnicodeEscape()
            {
                if (_position + 4 > _text.Length)
                {
                    throw Error("Incomplete Unicode escape sequence.");
                }

                int code = 0;
                for (int index = 0; index < 4; index++)
                {
                    int digit = HexValue(_text[_position++]);
                    if (digit < 0)
                    {
                        throw Error("Invalid Unicode escape sequence.");
                    }

                    code = (code << 4) | digit;
                }

                return (char)code;
            }

            private void ConsumeDigits(bool requireOne)
            {
                int start = _position;
                while (_position < _text.Length && _text[_position] >= '0' && _text[_position] <= '9')
                {
                    _position++;
                }

                if (requireOne && _position == start)
                {
                    throw Error("Expected a digit in JSON number.");
                }
            }

            private void ExpectKeyword(string keyword)
            {
                if (_position + keyword.Length > _text.Length
                    || string.CompareOrdinal(_text, _position, keyword, 0, keyword.Length) != 0)
                {
                    throw Error("Invalid JSON literal.");
                }

                _position += keyword.Length;
            }

            private bool TryConsume(char expected)
            {
                if (_position < _text.Length && _text[_position] == expected)
                {
                    _position++;
                    return true;
                }

                return false;
            }

            private void Expect(char expected)
            {
                if (!TryConsume(expected))
                {
                    throw Error("Unexpected JSON token.");
                }
            }

            private void SkipWhitespace()
            {
                while (_position < _text.Length
                    && (_text[_position] == ' ' || _text[_position] == '\t' || _text[_position] == '\r' || _text[_position] == '\n'))
                {
                    _position++;
                }
            }

            private FormatException Error(string message)
            {
                return new FormatException(message + " Position " + _position.ToString(CultureInfo.InvariantCulture) + ".");
            }

            private static int HexValue(char character)
            {
                if (character >= '0' && character <= '9') return character - '0';
                if (character >= 'A' && character <= 'F') return character - 'A' + 10;
                if (character >= 'a' && character <= 'f') return character - 'a' + 10;
                return -1;
            }
        }
    }
}
