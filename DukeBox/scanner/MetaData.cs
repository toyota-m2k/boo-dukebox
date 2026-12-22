using System;
using System.Collections.Generic;
using System.Text;

namespace DukeBox.scanner;

public interface IMetaData {
    string FileName { get; }
    MediaType Type { get; }
    DateTimeOffset CreationDate { get; }
    string ItemName { get; }
}
public interface IAVMetaData {
    TimeSpan Duration { get; }
}
public interface IImageMetaData {
    int Width { get; }
    int Height { get; }
}
public interface IMusicMetaData {
    string? Album { get; }
    string? Artist { get; }
    string? Title { get; }
}

public class VideoMetaData : IMetaData, IAVMetaData, IImageMetaData {
    public string FileName { get; set; } = string.Empty;
    public MediaType Type { get; set; } = MediaType.VIDEO;
    public DateTimeOffset CreationDate { get; set; } = DateTimeOffset.MinValue;
    public TimeSpan Duration { get; set; } = TimeSpan.Zero;
    public int Width { get; set; } = 0;
    public int Height { get; set; } = 0;
    public string ItemName => FileName;
}

public class AudioMetaData : IMetaData, IAVMetaData, IMusicMetaData {
    public string FileName { get; set; } = string.Empty;
    public MediaType Type { get; set; } = MediaType.AUDIO;
    public DateTimeOffset CreationDate { get; set; } = DateTimeOffset.MinValue;
    public TimeSpan Duration { get; set; } = TimeSpan.Zero;
    public string? Album { get; set; }
    public string? Artist { get; set; }
    public string? Title { get; set; }
    public string ItemName {
        get {
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(Title)) {
                sb.Append(Title.Trim());
            } else {
                sb.Append(FileName);
            }
            if (!string.IsNullOrWhiteSpace(Artist)) {
                sb.Append(" - ").Append(Artist.Trim());
            }
            if (!string.IsNullOrWhiteSpace(Album)) {
                sb.Append(" (").Append(Album.Trim()).Append(")");
            }
            return sb.ToString();
        }
    }
}

public class ImageMetaData : IMetaData, IImageMetaData {
    public string FileName { get; set; } = string.Empty;
    public MediaType Type { get; set; } = MediaType.PHOTO;
    public DateTimeOffset CreationDate { get; set; } = DateTimeOffset.MinValue;
    public int Width { get; set; } = 0;
    public int Height { get; set; } = 0;
    public string ItemName => FileName;
}
