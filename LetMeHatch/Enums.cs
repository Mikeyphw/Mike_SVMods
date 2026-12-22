namespace LetMeHatch.EnumsAndStrings;

public static class Enums
{
    public enum EditType
    {
        EggList,
        BirthText,
        CloneEggs,
        BreedingSystem
    }

    public enum IntegrationName
    {
        RoosterControlAddon,
        VanillaGame
    }

    public enum ItemType
    {
        Normal,
        Large,
        FertilizedEgg
    }

    public enum TextureInfoType
    {
        Original,
        Cloned
    }

    public enum TextureType
    {
        Adult,
        Baby,
        Harvested,
        Shop
    }

    public enum CloneItemType
    {
        Egg,
        Milk,
        Misc
    }


    public enum DynamicCloneTintMode
    {
        None,
        Grayscale,
        Multiply,
    }

    public enum ColorOptions
    {
        Saturation,
        Luminance,
        GrayscaleEdit,
        ColorEdit,
        MinLuminance,
        MaxLuminance
    }

    public static class Assets
    {
        public enum Object
        {
}
    }

    public enum AssetFolder
    {
        Objects
    }
}
