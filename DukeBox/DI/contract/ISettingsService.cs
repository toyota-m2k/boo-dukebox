using io.github.toyota32k.BooLib.Media;
using io.github.toyota32k.BooLib.Media.ffmpeg;
using System;

namespace DukeBox.DI.contract; 
public interface ISettingsService {
    // Media Sources
    TimeSpan ScanInterval { get; set; }

    // FFMpeg
    bool UseFFMpeg { get; set; }
    //EncoderVender FFMpegEncoderVender { get; set; }
    //bool PreferHardwareEncoder { get; set; }
    string FFMpegPath { get; set; }
    string WorkingPath { get; set; }

    // Converter
    int MaxLengthInPixel { get; set; }
    int MaxFrameRate { get; set; }
    uint MaxBitRate { get; set; }
    int CRF { get; set; }
    VideoCodecOption OutputVideoCodec { get; set; }

    // Converted Source
    bool AutoStartServer { get; set; }
    string ConvertedSourcePath { get; set; }
    // Server
    bool EnableHttp { get; set; }
    string ServerName { get; set; }
    string EnsureServerName { get; }
    int ServerPort { get; set; }
    int SSLServerPort { get; set; }
    bool EnableSSL { get; set; }
    bool EnableMDNSAdvertising { get; set; }
    string PFXFilePath { get; set; }
    string PFXPassword { get; set; }

    void Save();
}
