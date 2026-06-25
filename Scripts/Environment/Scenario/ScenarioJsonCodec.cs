using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GeoSim.Geography;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Decodes the strict Scenario schema without external serializer dependencies.</summary>
    public sealed class ScenarioJsonCodec
    {
        private const int MaximumDocumentLength = 5 * 1024 * 1024;

        /// <summary>Deserializes one Scenario JSON document.</summary>
        /// <param name="jsonText">Complete UTF-8-decoded JSON text.</param>
        /// <returns>Immutable authored scenario data.</returns>
        /// <exception cref="ArgumentNullException">The input is null.</exception>
        /// <exception cref="FormatException">The document is malformed or violates the JSON field schema.</exception>
        public ScenarioDefinition Deserialize(string jsonText)
        {
            if (jsonText == null)
            {
                throw new ArgumentNullException(nameof(jsonText));
            }

            if (jsonText.Length > MaximumDocumentLength)
            {
                throw new FormatException("Scenario document exceeds the supported size.");
            }

            JsonValue root = new JsonParser(jsonText).Parse();
            RequireKind(root, JsonKind.Object, "Scenario root");
            EnsureKeys(root, "schemaVersion", "scenarioId", "displayName", "requiresTerrain",
                "geographicReferenceOrigin", "entityDefinitions", "movementProfiles", "entityInstances", "events", "endCondition");

            int schemaVersion = ReadInt(root, "schemaVersion");
            if (schemaVersion != 1)
            {
                throw new UnsupportedScenarioVersionException(schemaVersion);
            }

            GeoCoordinate origin = ReadCoordinate(ReadRequired(root, "geographicReferenceOrigin"));
            bool requiresTerrain = ReadOptionalBoolean(root, "requiresTerrain", true);
            List<ScenarioEntityDefinition> definitions = ReadDefinitions(ReadRequired(root, "entityDefinitions"));
            List<MovementProfileDefinition> profiles = ReadProfiles(ReadRequired(root, "movementProfiles"));
            List<ScenarioEntityInstance> instances = ReadInstances(ReadRequired(root, "entityInstances"));
            List<ScenarioEventDefinition> events = ReadEvents(ReadRequired(root, "events"));
            ScenarioEndCondition endCondition = ReadEndCondition(ReadRequired(root, "endCondition"));
            return new ScenarioDefinition(
                schemaVersion,
                ReadString(root, "scenarioId"),
                ReadString(root, "displayName"),
                origin,
                requiresTerrain,
                definitions,
                profiles,
                instances,
                events,
                endCondition);
        }

        private static List<ScenarioEntityDefinition> ReadDefinitions(JsonValue value)
        {
            RequireKind(value, JsonKind.Array, "entityDefinitions");
            var result = new List<ScenarioEntityDefinition>(value.ArrayValue.Count);
            foreach (JsonValue item in value.ArrayValue)
            {
                RequireKind(item, JsonKind.Object, "entity definition");
                EnsureKeys(item, "definitionId", "kind", "displayName", "displayKey");
                result.Add(new ScenarioEntityDefinition(
                    ReadString(item, "definitionId"),
                    ReadString(item, "kind"),
                    ReadString(item, "displayName"),
                    ReadString(item, "displayKey")));
            }

            return result;
        }

        private static List<MovementProfileDefinition> ReadProfiles(JsonValue value)
        {
            RequireKind(value, JsonKind.Array, "movementProfiles");
            var result = new List<MovementProfileDefinition>(value.ArrayValue.Count);
            foreach (JsonValue item in value.ArrayValue)
            {
                RequireKind(item, JsonKind.Object, "movement profile");
                EnsureKeys(item, "profileId", "kind", "waypoints");
                JsonValue waypoints = ReadRequired(item, "waypoints");
                RequireKind(waypoints, JsonKind.Array, "waypoints");
                var points = new List<WaypointDefinition>(waypoints.ArrayValue.Count);
                foreach (JsonValue waypoint in waypoints.ArrayValue)
                {
                    RequireKind(waypoint, JsonKind.Object, "waypoint");
                    EnsureKeys(waypoint, "position", "travelTicks", "holdTicks");
                    points.Add(new WaypointDefinition(
                        ReadCoordinate(ReadRequired(waypoint, "position")),
                        ReadLong(waypoint, "travelTicks"),
                        ReadOptionalLong(waypoint, "holdTicks", 0)));
                }

                result.Add(new MovementProfileDefinition(
                    ReadString(item, "profileId"),
                    ReadString(item, "kind"),
                    points));
            }

            return result;
        }

        private static List<ScenarioEntityInstance> ReadInstances(JsonValue value)
        {
            RequireKind(value, JsonKind.Array, "entityInstances");
            var result = new List<ScenarioEntityInstance>(value.ArrayValue.Count);
            foreach (JsonValue item in value.ArrayValue)
            {
                RequireKind(item, JsonKind.Object, "entity instance");
                EnsureKeys(item, "instanceKey", "definitionId", "initialPosition", "groundSnap", "spawnTick",
                    "movementProfileId", "movementStartDelayTicks");
                result.Add(new ScenarioEntityInstance(
                    ReadString(item, "instanceKey"),
                    ReadString(item, "definitionId"),
                    ReadCoordinate(ReadRequired(item, "initialPosition")),
                    ReadOptionalBoolean(item, "groundSnap", false),
                    ReadLong(item, "spawnTick"),
                    ReadOptionalNullableString(item, "movementProfileId"),
                    ReadOptionalLong(item, "movementStartDelayTicks", 0)));
            }

            return result;
        }

        private static List<ScenarioEventDefinition> ReadEvents(JsonValue value)
        {
            RequireKind(value, JsonKind.Array, "events");
            var result = new List<ScenarioEventDefinition>(value.ArrayValue.Count);
            foreach (JsonValue item in value.ArrayValue)
            {
                RequireKind(item, JsonKind.Object, "scenario event");
                EnsureKeys(item, "eventId", "dueTick", "sequence", "kind", "instanceKey");
                string kindName = ReadString(item, "kind");
                ScenarioEventKind kind;
                if (!Enum.TryParse(kindName, false, out kind) || !Enum.IsDefined(typeof(ScenarioEventKind), kind))
                {
                    throw new FormatException("Unsupported scenario event kind: " + kindName + ".");
                }

                result.Add(new ScenarioEventDefinition(
                    ReadString(item, "eventId"),
                    ReadLong(item, "dueTick"),
                    ReadInt(item, "sequence"),
                    kind,
                    ReadOptionalNullableString(item, "instanceKey")));
            }

            return result;
        }

        private static ScenarioEndCondition ReadEndCondition(JsonValue value)
        {
            RequireKind(value, JsonKind.Object, "endCondition");
            EnsureKeys(value, "kind", "dueTick");
            string kindName = ReadString(value, "kind");
            ScenarioEndConditionKind kind;
            if (!Enum.TryParse(kindName, false, out kind) || !Enum.IsDefined(typeof(ScenarioEndConditionKind), kind))
            {
                throw new FormatException("Unsupported scenario end condition: " + kindName + ".");
            }

            if (kind == ScenarioEndConditionKind.AtTick && !value.ObjectValue.ContainsKey("dueTick"))
            {
                throw new FormatException("AtTick requires dueTick.");
            }

            if (kind != ScenarioEndConditionKind.AtTick && value.ObjectValue.ContainsKey("dueTick"))
            {
                throw new FormatException("Only AtTick accepts dueTick.");
            }

            return new ScenarioEndCondition(kind, ReadOptionalLong(value, "dueTick", 0));
        }

        private static GeoCoordinate ReadCoordinate(JsonValue value)
        {
            RequireKind(value, JsonKind.Object, "coordinate");
            EnsureKeys(value, "latitudeDegrees", "longitudeDegrees", "ellipsoidalHeightMeters");
            try
            {
                return new GeoCoordinate(
                    ReadDouble(value, "latitudeDegrees"),
                    ReadDouble(value, "longitudeDegrees"),
                    ReadDouble(value, "ellipsoidalHeightMeters"));
            }
            catch (ArgumentException exception)
            {
                throw new FormatException("Scenario contains an invalid WGS84 coordinate.", exception);
            }
        }

        private static JsonValue ReadRequired(JsonValue parent, string key)
        {
            JsonValue value;
            if (!parent.ObjectValue.TryGetValue(key, out value))
            {
                throw new FormatException("Required Scenario property is missing: " + key + ".");
            }

            return value;
        }

        private static string ReadString(JsonValue parent, string key)
        {
            JsonValue value = ReadRequired(parent, key);
            RequireKind(value, JsonKind.String, key);
            return value.StringValue;
        }

        private static string ReadOptionalNullableString(JsonValue parent, string key)
        {
            JsonValue value;
            if (!parent.ObjectValue.TryGetValue(key, out value) || value.Kind == JsonKind.Null)
            {
                return null;
            }

            RequireKind(value, JsonKind.String, key);
            return value.StringValue;
        }

        private static bool ReadOptionalBoolean(JsonValue parent, string key, bool defaultValue)
        {
            JsonValue value;
            if (!parent.ObjectValue.TryGetValue(key, out value))
            {
                return defaultValue;
            }

            RequireKind(value, JsonKind.Boolean, key);
            return value.BooleanValue;
        }

        private static double ReadDouble(JsonValue parent, string key)
        {
            JsonValue value = ReadRequired(parent, key);
            RequireKind(value, JsonKind.Number, key);
            double result;
            if (!double.TryParse(value.ScalarValue, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                || double.IsNaN(result) || double.IsInfinity(result))
            {
                throw new FormatException("Scenario number is outside the supported finite range: " + key + ".");
            }

            return result;
        }

        private static int ReadInt(JsonValue parent, string key)
        {
            JsonValue value = ReadRequired(parent, key);
            RequireKind(value, JsonKind.Number, key);
            int result;
            if (!int.TryParse(value.ScalarValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            {
                throw new FormatException("Scenario value must be a 32-bit integer: " + key + ".");
            }

            return result;
        }

        private static long ReadLong(JsonValue parent, string key)
        {
            JsonValue value = ReadRequired(parent, key);
            RequireKind(value, JsonKind.Number, key);
            long result;
            if (!long.TryParse(value.ScalarValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            {
                throw new FormatException("Scenario value must be a 64-bit integer: " + key + ".");
            }

            return result;
        }

        private static long ReadOptionalLong(JsonValue parent, string key, long defaultValue)
        {
            JsonValue value;
            if (!parent.ObjectValue.TryGetValue(key, out value))
            {
                return defaultValue;
            }

            RequireKind(value, JsonKind.Number, key);
            long result;
            if (!long.TryParse(value.ScalarValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            {
                throw new FormatException("Scenario value must be a 64-bit integer: " + key + ".");
            }

            return result;
        }

        private static void EnsureKeys(JsonValue value, params string[] allowed)
        {
            var keys = new HashSet<string>(allowed, StringComparer.Ordinal);
            foreach (string key in value.ObjectValue.Keys)
            {
                if (!keys.Contains(key))
                {
                    throw new FormatException("Unknown Scenario property: " + key + ".");
                }
            }
        }

        private static void RequireKind(JsonValue value, JsonKind kind, string label)
        {
            if (value == null || value.Kind != kind)
            {
                throw new FormatException("Scenario property has an invalid JSON type: " + label + ".");
            }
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

        private sealed class JsonValue
        {
            public JsonKind Kind { get; private set; }
            public Dictionary<string, JsonValue> ObjectValue { get; private set; }
            public List<JsonValue> ArrayValue { get; private set; }
            public string StringValue { get; private set; }
            public string ScalarValue { get; private set; }
            public bool BooleanValue { get; private set; }

            public static JsonValue Object(Dictionary<string, JsonValue> value)
            {
                return new JsonValue { Kind = JsonKind.Object, ObjectValue = value };
            }

            public static JsonValue Array(List<JsonValue> value)
            {
                return new JsonValue { Kind = JsonKind.Array, ArrayValue = value };
            }

            public static JsonValue String(string value)
            {
                return new JsonValue { Kind = JsonKind.String, StringValue = value };
            }

            public static JsonValue Scalar(JsonKind kind, string value, bool booleanValue = false)
            {
                return new JsonValue { Kind = kind, ScalarValue = value, BooleanValue = booleanValue };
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

            public JsonValue Parse()
            {
                SkipWhitespace();
                JsonValue value = ParseValue(0);
                SkipWhitespace();
                if (_position != _text.Length)
                {
                    throw Error("Unexpected content after the JSON value.");
                }

                return value;
            }

            private JsonValue ParseValue(int depth)
            {
                if (depth > 64 || _position >= _text.Length)
                {
                    throw Error("JSON nesting is too deep or the document is incomplete.");
                }

                char character = _text[_position];
                if (character == '{') return ParseObject(depth + 1);
                if (character == '[') return ParseArray(depth + 1);
                if (character == '"') return JsonValue.String(ParseString());
                if (character == 't') { ExpectKeyword("true"); return JsonValue.Scalar(JsonKind.Boolean, null, true); }
                if (character == 'f') { ExpectKeyword("false"); return JsonValue.Scalar(JsonKind.Boolean, null, false); }
                if (character == 'n') { ExpectKeyword("null"); return JsonValue.Scalar(JsonKind.Null, null); }
                return ParseNumber();
            }

            private JsonValue ParseObject(int depth)
            {
                _position++;
                SkipWhitespace();
                var values = new Dictionary<string, JsonValue>(StringComparer.Ordinal);
                if (TryConsume('}')) return JsonValue.Object(values);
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
                    JsonValue value = ParseValue(depth);
                    if (values.ContainsKey(key))
                    {
                        throw Error("Duplicate JSON object property.");
                    }

                    values.Add(key, value);

                    SkipWhitespace();
                    if (TryConsume('}')) return JsonValue.Object(values);
                    Expect(',');
                }
            }

            private JsonValue ParseArray(int depth)
            {
                _position++;
                SkipWhitespace();
                var values = new List<JsonValue>();
                if (TryConsume(']')) return JsonValue.Array(values);
                while (true)
                {
                    SkipWhitespace();
                    values.Add(ParseValue(depth));
                    SkipWhitespace();
                    if (TryConsume(']')) return JsonValue.Array(values);
                    Expect(',');
                }
            }

            private JsonValue ParseNumber()
            {
                int start = _position;
                TryConsume('-');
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

                if (TryConsume('.')) ConsumeDigits(true);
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

                return JsonValue.Scalar(JsonKind.Number, number);
            }

            private string ParseString()
            {
                Expect('"');
                var builder = new StringBuilder();
                while (_position < _text.Length)
                {
                    char character = _text[_position++];
                    if (character == '"') return builder.ToString();
                    if (character < 0x20) throw Error("Control character in JSON string.");
                    if (character != '\\')
                    {
                        builder.Append(character);
                        continue;
                    }

                    if (_position >= _text.Length) throw Error("Incomplete JSON escape.");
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
                        default: throw Error("Invalid JSON escape.");
                    }
                }

                throw Error("Unterminated JSON string.");
            }

            private char ParseUnicodeEscape()
            {
                if (_position + 4 > _text.Length) throw Error("Incomplete Unicode escape.");
                ushort value;
                if (!ushort.TryParse(_text.Substring(_position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
                {
                    throw Error("Invalid Unicode escape.");
                }

                _position += 4;
                return (char)value;
            }

            private void ConsumeDigits(bool requireOne)
            {
                int start = _position;
                while (_position < _text.Length && _text[_position] >= '0' && _text[_position] <= '9') _position++;
                if (requireOne && start == _position) throw Error("Expected a JSON digit.");
            }

            private void ExpectKeyword(string keyword)
            {
                if (_position + keyword.Length > _text.Length
                    || string.CompareOrdinal(_text, _position, keyword, 0, keyword.Length) != 0)
                {
                    throw Error("Invalid JSON keyword.");
                }

                _position += keyword.Length;
            }

            private bool TryConsume(char character)
            {
                if (_position < _text.Length && _text[_position] == character)
                {
                    _position++;
                    return true;
                }

                return false;
            }

            private void Expect(char character)
            {
                if (!TryConsume(character)) throw Error("Expected '" + character + "'.");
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
        }
    }

    /// <summary>Indicates that a scenario document declares an unsupported version.</summary>
    public sealed class UnsupportedScenarioVersionException : FormatException
    {
        /// <summary>Initializes the exception for the unsupported schema version.</summary>
        public UnsupportedScenarioVersionException(int schemaVersion)
            : base("Scenario schema version " + schemaVersion.ToString(CultureInfo.InvariantCulture) + " is not supported.")
        {
            SchemaVersion = schemaVersion;
        }

        /// <summary>Gets the unsupported schema version.</summary>
        public int SchemaVersion { get; }
    }
}
