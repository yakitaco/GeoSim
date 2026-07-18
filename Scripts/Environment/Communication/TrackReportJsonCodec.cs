using System;
using System.Globalization;
using System.Text;
using GeoSim.Core;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Communication
{
    /// <summary>Encodes estimate-only reports as deterministic versioned JSON.</summary>
    public sealed class TrackReportJsonCodec : ICommunicationCodec
    {
        /// <inheritdoc />
        public byte[] Encode(CommunicationMessage message)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            if (message.SchemaVersion != CommunicationMessage.CurrentSchemaVersion
                || message.MessageType != CommunicationMessageType.TrackReport)
            {
                throw new ArgumentException("The message schema or type is not supported.", nameof(message));
            }

            var builder = new StringBuilder(512);
            builder.Append("{\"schemaVersion\":");
            AppendInteger(builder, message.SchemaVersion);
            builder.Append(",\"messageId\":");
            AppendUnsigned(builder, message.MessageId.Value);
            builder.Append(",\"messageType\":\"TrackReport\",\"sourceFacilityId\":");
            AppendUnsigned(builder, message.SourceFacilityId.Value);
            builder.Append(",\"destinationFacilityId\":");
            AppendUnsigned(builder, message.DestinationFacilityId.Value);
            builder.Append(",\"createdAtTick\":");
            AppendInteger(builder, message.CreatedAtTickIndex);
            builder.Append(",\"sentAtTick\":");
            AppendInteger(builder, message.SentAtTickIndex);
            builder.Append(",\"expiryTickIndex\":");
            AppendInteger(builder, message.ExpiryTickIndex);
            builder.Append(",\"createdAtSeconds\":");
            AppendNumber(builder, message.CreatedAtSeconds);
            builder.Append(",\"sentAtSeconds\":");
            AppendNumber(builder, message.SentAtSeconds);
            builder.Append(",\"expiryAtSeconds\":");
            AppendNumber(builder, message.ExpiryAtSeconds);
            builder.Append(",\"priority\":\"");
            builder.Append(message.Priority.ToString());
            builder.Append("\",\"payload\":");
            AppendSnapshot(builder, message.Payload);
            builder.Append('}');
            return Encoding.UTF8.GetBytes(builder.ToString());
        }

        private static void AppendSnapshot(StringBuilder builder, TrackSnapshot snapshot)
        {
            builder.Append("{\"trackId\":");
            AppendUnsigned(builder, snapshot.TrackId.Value);
            builder.Append(",\"version\":");
            AppendInteger(builder, snapshot.Version);
            builder.Append(",\"status\":\"");
            builder.Append(snapshot.Status.ToString());
            builder.Append("\",\"createdAtSeconds\":");
            AppendNumber(builder, snapshot.CreatedAtSeconds);
            builder.Append(",\"lastUpdatedAtSeconds\":");
            AppendNumber(builder, snapshot.LastUpdatedAtSeconds);
            builder.Append(",\"lastObservedAtSeconds\":");
            AppendNumber(builder, snapshot.LastObservedAtSeconds);
            builder.Append(",\"lastReceivedAtSeconds\":");
            AppendNumber(builder, snapshot.LastReceivedAtSeconds);
            builder.Append(",\"createdAtTick\":");
            AppendInteger(builder, snapshot.CreatedAtTickIndex);
            builder.Append(",\"lastUpdatedTick\":");
            AppendInteger(builder, snapshot.LastUpdatedTickIndex);
            builder.Append(",\"lastObservedTick\":");
            AppendInteger(builder, snapshot.LastObservedTickIndex);
            builder.Append(",\"lastReceivedTick\":");
            AppendInteger(builder, snapshot.LastReceivedTickIndex);
            builder.Append(",\"ownerFacilityId\":");
            AppendUnsigned(builder, snapshot.OwnerFacilityId.Value);
            builder.Append(",\"estimatedCoordinate\":{\"latitudeDegrees\":");
            AppendNumber(builder, snapshot.EstimatedCoordinate.LatitudeDegrees);
            builder.Append(",\"longitudeDegrees\":");
            AppendNumber(builder, snapshot.EstimatedCoordinate.LongitudeDegrees);
            builder.Append(",\"ellipsoidalHeightMeters\":");
            AppendNumber(builder, snapshot.EstimatedCoordinate.EllipsoidalHeightMeters);
            builder.Append("},\"positionUncertaintyMeters\":");
            AppendNumber(builder, snapshot.PositionUncertaintyMeters);
            builder.Append(",\"confidence\":");
            AppendNumber(builder, snapshot.Confidence);
            builder.Append(",\"detectionClass\":\"");
            builder.Append(snapshot.DetectionClass.ToString());
            builder.Append("\",\"motionStateEstimate\":\"");
            builder.Append(snapshot.MotionStateEstimate.ToString());
            builder.Append("\",\"associationAmbiguous\":");
            builder.Append(snapshot.AssociationAmbiguous ? "true" : "false");
            builder.Append(",\"fusionConflict\":");
            builder.Append(snapshot.FusionConflict ? "true" : "false");
            builder.Append(",\"sourceFacilityIds\":[");
            for (int index = 0; index < snapshot.SourceFacilityIds.Count; index++)
            {
                if (index > 0)
                {
                    builder.Append(',');
                }

                AppendUnsigned(builder, snapshot.SourceFacilityIds[index].Value);
            }

            builder.Append("],\"sourceSensorIds\":[");
            for (int index = 0; index < snapshot.SourceSensorIds.Count; index++)
            {
                if (index > 0)
                {
                    builder.Append(',');
                }

                AppendString(builder, snapshot.SourceSensorIds[index].Value);
            }

            builder.Append("]}");
        }

        private static void AppendString(StringBuilder builder, string value)
        {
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
                            builder.Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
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

        private static void AppendNumber(StringBuilder builder, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void AppendInteger(StringBuilder builder, long value)
        {
            builder.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        private static void AppendUnsigned(StringBuilder builder, ulong value)
        {
            builder.Append(value.ToString(CultureInfo.InvariantCulture));
        }
    }
}
