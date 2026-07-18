namespace GeoSim.Environment.Communication
{
    /// <summary>Serializes a validated estimate-only communication message for bounded queue accounting.</summary>
    public interface ICommunicationCodec
    {
        /// <summary>Encodes a supported message into its canonical UTF-8 representation.</summary>
        byte[] Encode(CommunicationMessage message);
    }
}
