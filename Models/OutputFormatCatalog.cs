namespace FluFlowMedia.Models;

public record OutputFormatInfo(string Extension, string DefaultCodec);

public static class OutputFormatCatalog
{
    public static Dictionary<string, OutputFormatInfo> GetFormats(string nodeType) => nodeType switch
    {
        "file_output" => new()
        {
            ["MP4"] = new("mp4", "libx264"),
            ["MKV"] = new("mkv", "libx264"),
            ["MOV"] = new("mov", "libx264"),
            ["AVI"] = new("avi", "mpeg4"),
            ["WebM"] = new("webm", "libvpx-vp9"),
        },
        "audio_output" => new()
        {
            ["M4A"] = new("m4a", "aac"),
            ["MP3"] = new("mp3", "libmp3lame"),
            ["WAV"] = new("wav", "pcm_s16le"),
            ["FLAC"] = new("flac", "flac"),
            ["OGG"] = new("ogg", "libvorbis"),
        },
        "image_output" => new()
        {
            ["PNG"] = new("png", "png"),
            ["JPG"] = new("jpg", "mjpeg"),
            ["WebP"] = new("webp", "libwebp"),
        },
        "subtitle_output" => new()
        {
            ["SRT"] = new("srt", "srt"),
            ["ASS"] = new("ass", "ass"),
            ["VTT"] = new("vtt", "webvtt"),
        },
        _ => new()
    };
}
