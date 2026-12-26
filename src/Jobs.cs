using System;
using System.Windows.Forms;

namespace YtDlpSimple
{
    interface ISeparatorItem
    {
        bool IsSeparator { get; }
    }

    class OptionItem : ISeparatorItem
    {
        public string Key;
        public string Label;
        public string Value;
        public bool IsSeparator { get; set; }

        public OptionItem(string key, string label, string value, bool isSeparator)
        {
            Key = key;
            Label = label;
            Value = value;
            IsSeparator = isSeparator;
        }

        public override string ToString() { return Label; }
    }

    class FormatPreset : ISeparatorItem
    {
        public string Key;
        public string Label;
        public bool IsAudio;
        public bool IsSeparator { get; set; }
        public string ExtraArgs;

        public FormatPreset(string key, string label, bool isAudio, string extraArgs, bool isSeparator)
        {
            Key = key;
            Label = label;
            IsAudio = isAudio;
            ExtraArgs = extraArgs;
            IsSeparator = isSeparator;
        }

        public override string ToString() { return Label; }
    }

    class QualityOption : ISeparatorItem
    {
        public string Label;
        public string FormatSelector;
        public bool IsCustomStream;
        public bool IsAudioOnly;
        public bool IsSeparator { get; set; }

        public QualityOption(string label, string selector, bool isCustomStream, bool isAudioOnly, bool isSeparator)
        {
            Label = label;
            FormatSelector = selector;
            IsCustomStream = isCustomStream;
            IsAudioOnly = isAudioOnly;
            IsSeparator = isSeparator;
        }

        public override string ToString() { return Label; }
    }

    class ConvertFormatPreset : ISeparatorItem
    {
        public string Key;
        public string Label;
        public string Extension;
        public bool IsAudioOnly;
        public bool IsCopy;
        public bool IsGif;
        public bool IsProRes;
        public bool IsImage;
        public bool IsSeparator { get; set; }

        public ConvertFormatPreset(string key, string label, string ext, bool isAudioOnly, bool isCopy, bool isGif, bool isProRes, bool isSeparator)
            : this(key, label, ext, isAudioOnly, isCopy, isGif, isProRes, false, isSeparator)
        {
        }

        public ConvertFormatPreset(string key, string label, string ext, bool isAudioOnly, bool isCopy, bool isGif, bool isProRes, bool isImage, bool isSeparator)
        {
            Key = key;
            Label = label;
            Extension = ext;
            IsAudioOnly = isAudioOnly;
            IsCopy = isCopy;
            IsGif = isGif;
            IsProRes = isProRes;
            IsImage = isImage;
            IsSeparator = isSeparator;
        }

        public override string ToString() { return Label; }
    }

    class YtDlpJobOptions
    {
        public string Url;
        public string Folder;
        public FormatPreset Preset;
        public QualityOption Quality;
        public bool AllowPlaylist;
        public string TrimStart;
        public string TrimEnd;
        public string SubtitlesKey;
        public string CookiesBrowser;
        public string SponsorBlockKey;
        public bool EmbedThumbMeta;
        public bool SplitChapters;
        public string RateLimit;
        public string ProxyUrl;
        public string OutputTemplate;
    }

    class FfmpegJobOptions
    {
        public string InputFile;
        public string OutputFile;
        public ConvertFormatPreset Format;
        public string QualityKey;   // high, balanced, compact, copy
        public string ResolutionKey; // orig, 2160, 1080, 720, 480, vertical
        public string FpsKey;       // orig, 60, 30, 24
        public string TrimStart;
        public string TrimEnd;
        public string AudioModeKey; // keep, loudnorm, mute
        public string RotationKey;  // none, cw90, ccw90, rot180
        public double TargetSizeMb; // >0 enables 2-pass target size encoding (e.g. 10 MB for Discord)
    }

    enum CloudProvider
    {
        GoogleDrive,
        OneDrive,
        Dropbox,
        Zoho
    }

    enum RcloneTransferMode
    {
        DriveToPc,
        DriveToDrive,
        PcToDrive
    }

    class RcloneJobOptions
    {
        public RcloneTransferMode Mode;
        public CloudProvider SourceProvider;
        public CloudProvider DestinationProvider;
        public string SourceDriveId;
        public string SourceRemoteSpec;
        public string SourceLocalPath;
        public bool IsSingleFile;
        public string DestinationFolder;
        public string DestinationDriveId;
        public string DestinationRemoteSpec;
        public string SubfolderName;
        public int Transfers;
        public string BwLimit;
    }

    class ToolPackageInfo
    {
        public string Key;
        public string Name;
        public string Description;
        public string RepoUrl;
        public bool Installed;
        public bool IsSystemPath;
        public long SizeBytes;
        public string PathInfo;
    }
}
