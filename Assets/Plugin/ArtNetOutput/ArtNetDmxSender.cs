using System;
using System.Net;
using System.Net.Sockets;
using ArtNet.Packets;

namespace HNode.ArtNetOutput
{
    public sealed class ArtNetDmxSender : IDisposable
    {
        public const int ChannelsPerUniverse = 512;
        public const ushort MaxUniverse = 0x7FFF; // 15-bit Port-Address

        private readonly Socket socket;
        private readonly byte[] sequences = new byte[MaxUniverse + 1];

        public ArtNetDmxSender()
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)
            {
                EnableBroadcast = true
            };
        }

        public void SendDmx(ushort universe, byte[] dmx, IPEndPoint endPoint)
        {
            if (universe > MaxUniverse) return;

            int length = Math.Min(dmx.Length, ChannelsPerUniverse);
            if (length < 2) length = 2;
            if ((length & 1) == 1) length++;

            byte[] payload = dmx;
            if (payload.Length != length)
            {
                payload = new byte[length];
                Buffer.BlockCopy(dmx, 0, payload, 0, Math.Min(dmx.Length, length));
            }

            byte seq = sequences[universe];
            seq = (byte)(seq == 255 ? 1 : seq + 1);
            sequences[universe] = seq;

            var packet = new DmxPacket
            {
                Sequence = seq,
                Physical = 0,
                Universe = universe,
                Dmx = payload
            };

            var data = packet.ToByteArray();
            if (data == null) return;

            socket.SendTo(data, endPoint);
        }

        public void Dispose()
        {
            socket.Dispose();
        }
    }
}
