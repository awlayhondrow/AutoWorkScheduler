// Stand-ins for the only game types the tested files use.
namespace Verse
{
    public class ModContentPack
    {
        public string PackageId;
    }

    public class Def
    {
        public string defName;
        public ushort shortHash;
        public ModContentPack modContentPack;
    }

    public class WorkTypeDef : Def
    {
        public string labelShort;
        public string gerundLabel;
        public int naturalPriority;
        public bool visible = true;
    }
}
