using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using HNode.ArtNetOutput;
using TMPro;
using UnityEngine;

/// <summary>
/// Sends the merged DMX buffer out as Art-Net (ArtDmx) packets.
/// </summary>
public class ArtNetExporter : IExporter
{
    public string targetAddress = "255.255.255.255";
    public EquationNumber port = 6454;
    public EquationNumber startUniverse = 0;
    /// <summary>Maximum universes to send. Capped to the universes actually present in the DMX buffer.</summary>
    public EquationNumber universeCount = int.MaxValue;
    public EquationNumber outputUniverseOffset = 0;
    public EquationNumber maxRefreshRate = 44;

    private ArtNetDmxSender sender;
    private IPEndPoint endPoint;
    private readonly Stopwatch sendTimer = new Stopwatch();
    private byte[] universeBuffer = new byte[ArtNetDmxSender.ChannelsPerUniverse];

    public void Construct()
    {
        sender = new ArtNetDmxSender();
        UpdateEndPoint();
        sendTimer.Restart();
    }

    public void Deconstruct()
    {
        sender?.Dispose();
        sender = null;
        endPoint = null;
    }

    private void UpdateEndPoint()
    {
        endPoint = null;
        if (!IPAddress.TryParse(targetAddress, out var address))
        {
            UnityEngine.Debug.LogError($"Art-Net Exporter: invalid target address '{targetAddress}'");
            return;
        }

        int p = port;
        if (p < 1 || p > 65535)
        {
            UnityEngine.Debug.LogError($"Art-Net Exporter: invalid port {p}");
            return;
        }

        endPoint = new IPEndPoint(address, p);
        WarnIfLoopingBack(address, p);
    }

    private void WarnIfLoopingBack(IPAddress address, int p)
    {
        if (Loader.showconf == null || p != Loader.showconf.ArtNetPort || (int)outputUniverseOffset != 0)
            return;

        bool reachesSelf = IPAddress.IsLoopback(address)
            || address.Equals(IPAddress.Broadcast)
            || address.GetAddressBytes()[3] == 255;

        if (reachesSelf)
        {
            UnityEngine.Debug.LogWarning(
                "Art-Net Exporter: sending to the same port HNode receives on, via loopback/broadcast, with no universe offset. " +
                "Output will be fed back into HNode's input. Use a different port, a unicast target, or an output universe offset.");
        }
    }

    public void InitFrame(ref List<byte> channelValues) { }

    public void SerializeChannel(byte channelValue, int channel) { }

    public void CompleteFrame(ref List<byte> channelValues)
    {
        if (sender == null || endPoint == null) return;

        int rate = maxRefreshRate;
        if (rate > 0)
        {
            if (sendTimer.Elapsed.TotalSeconds < 1.0 / rate) return;
            sendTimer.Restart();
        }

        int first = Math.Max(0, (int)startUniverse);
        int systemUniverses = (channelValues.Count + ArtNetDmxSender.ChannelsPerUniverse - 1) / ArtNetDmxSender.ChannelsPerUniverse;
        //long math so the int.MaxValue default doesnt overflow when added to the start universe
        int last = (int)Math.Min((long)first + Math.Max(0, (int)universeCount), systemUniverses);
        int offset = outputUniverseOffset;

        for (int u = first; u < last; u++)
        {
            int wireUniverse = u + offset;
            if (wireUniverse < 0 || wireUniverse > ArtNetDmxSender.MaxUniverse) continue;

            int baseChannel = u * ArtNetDmxSender.ChannelsPerUniverse;
            for (int c = 0; c < ArtNetDmxSender.ChannelsPerUniverse; c++)
            {
                int idx = baseChannel + c;
                universeBuffer[c] = idx < channelValues.Count ? channelValues[idx] : (byte)0;
            }

            try
            {
                sender.SendDmx((ushort)wireUniverse, universeBuffer, endPoint);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"Art-Net Exporter: send failed: {ex.Message}");
                return;
            }
        }
    }

    public void FrameRendered(ref Texture2D texture) { }

    private TMP_InputField targetAddressField;
    private TMP_InputField portField;
    private TMP_InputField startUniverseField;
    private TMP_InputField universeCountField;
    private TMP_InputField outputUniverseOffsetField;
    private TMP_InputField maxRefreshRateField;

    public void ConstructUserInterface(RectTransform rect)
    {
        targetAddressField = Util.AddInputField(rect, "Target IP")
            .WithText(targetAddress)
            .WithCallback((value) => { targetAddress = value; UpdateEndPoint(); });

        portField = Util.AddInputField(rect, "Port")
            .WithText(port)
            .WithCallback((value) => { port = value; UpdateEndPoint(); });

        startUniverseField = Util.AddInputField(rect, "Start Universe")
            .WithText(startUniverse)
            .WithCallback((value) => { startUniverse = value; });

        universeCountField = Util.AddInputField(rect, "Universe Count")
            .WithText(universeCount)
            .WithCallback((value) => { universeCount = value; });

        outputUniverseOffsetField = Util.AddInputField(rect, "Output Universe Offset")
            .WithText(outputUniverseOffset)
            .WithCallback((value) => { outputUniverseOffset = value; UpdateEndPoint(); });

        maxRefreshRateField = Util.AddInputField(rect, "Max Refresh Rate (Hz)")
            .WithText(maxRefreshRate)
            .WithCallback((value) => { maxRefreshRate = value; });
    }

    public void DeconstructUserInterface() { }

    public void UpdateUserInterface() { }
}
