using System;
using System.Collections.Generic;

namespace YuyeCardImporter
{
    public enum ImportFileKind
    {
        CharacterCard,
        SceneCard,
        Zipmod,
        UnpackedZipmod,
        EyeTexture,
        FaceTexture,
        BodyTexture,
        OtherTexture,
        Archive,
        Ignored
    }

    public sealed class ScanItem
    {
        public string SourcePath { get; set; }
        public string RelativePath { get; set; }
        public string GroupName { get; set; }
        public ImportFileKind Kind { get; set; }
        public string CardFormat { get; set; }
        public long Length { get; set; }

        public bool IsMod
        {
            get
            {
                return Kind == ImportFileKind.Zipmod ||
                       Kind == ImportFileKind.UnpackedZipmod;
            }
        }

        public bool IsCard
        {
            get { return Kind == ImportFileKind.CharacterCard || Kind == ImportFileKind.SceneCard; }
        }

        public bool IsTexture
        {
            get
            {
                return Kind == ImportFileKind.EyeTexture ||
                       Kind == ImportFileKind.FaceTexture ||
                       Kind == ImportFileKind.BodyTexture ||
                       Kind == ImportFileKind.OtherTexture;
            }
        }
    }

    public sealed class ScanResult
    {
        public ScanResult()
        {
            Items = new List<ScanItem>();
            Warnings = new List<string>();
        }

        public string SourceRoot { get; set; }
        public List<ScanItem> Items { get; private set; }
        public List<string> Warnings { get; private set; }
    }

    public sealed class GroupSummary
    {
        public string Name { get; set; }
        public int Cards { get; set; }
        public int Scenes { get; set; }
        public int Mods { get; set; }
        public int Textures { get; set; }
        public int Archives { get; set; }
        public int Ignored { get; set; }
        public long ImportableBytes { get; set; }
    }

    public sealed class GameRootInfo
    {
        public string Root { get; set; }
        public bool DirectoryExists { get; set; }
        public bool HasUserData { get; set; }
        public bool HasMods { get; set; }
        public bool HasBepInEx { get; set; }
        public bool HasGameExecutable { get; set; }
        public bool HasBrowserFolders { get; set; }
        public bool HasSideloader { get; set; }

        public bool IsRecognized
        {
            get
            {
                return DirectoryExists &&
                       (HasGameExecutable || (HasUserData && HasBepInEx));
            }
        }
    }

    public sealed class ImportMapping
    {
        public ScanItem Item { get; set; }
        public string DestinationPath { get; set; }
        public string DestinationRelativePath { get; set; }
    }

    public sealed class ImportPlan
    {
        public ImportPlan()
        {
            Mappings = new List<ImportMapping>();
        }

        public string SourceRoot { get; set; }
        public string GameRoot { get; set; }
        public string RequestedCategory { get; set; }
        public string EffectiveCategory { get; set; }
        public bool IncludeArchives { get; set; }
        public bool ImportModsDisabled { get; set; }
        public bool PreserveCardFolders { get; set; }
        public bool PreserveModFolders { get; set; }
        public bool PreserveSceneFolders { get; set; }
        public List<ImportMapping> Mappings { get; private set; }
        public long TotalBytes { get; set; }
    }

    public sealed class ImportProgress
    {
        public int CompletedFiles { get; set; }
        public int TotalFiles { get; set; }
        public long CompletedBytes { get; set; }
        public long TotalBytes { get; set; }
        public string CurrentRelativePath { get; set; }
    }

    public sealed class ImportResult
    {
        public string EffectiveCategory { get; set; }
        public int CopiedFiles { get; set; }
        public long CopiedBytes { get; set; }
        public int PackedZipmods { get; set; }
        public string ManifestPath { get; set; }
        public bool Cancelled { get; set; }
    }
}
