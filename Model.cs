using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace Guiwei
{
    [DataContract]
    public class Display
    {
        [DataMember] public string Id = "";
        [DataMember] public string Name = "";
        [DataMember] public bool Primary = false;
        [DataMember] public int X = 0;
        [DataMember] public int Y = 0;
        [DataMember] public int W = 0;
        [DataMember] public int H = 0;
        [DataMember] public int Dpi = 0;
        [DataMember] public int StepX = 0;
        [DataMember] public int StepY = 0;
        [DataMember] public int OriginX = 0;
        [DataMember] public int OriginY = 0;

        public Display()
        {
        }
    }

    [DataContract]
    public class IconItem
    {
        [DataMember] public string Id = "";
        [DataMember] public string Path = "";
        [DataMember] public string Label = "";
        [DataMember] public string Screen = "";
        [DataMember] public int X = 0;
        [DataMember] public int Y = 0;

        public IconItem()
        {
        }
    }

    [DataContract]
    public class Layout
    {
        public const string SourceAuto = "auto";
        public const string SourceManualCommon = "manual-common";
        public const string SourceManualDedicated = "manual-dedicated";

        [DataMember] public long Utc = 0;
        [DataMember] public int Size = 0;
        [DataMember] public bool Auto = false;
        [DataMember] public bool Snap = false;
        [DataMember] public string Source = "";
        [DataMember] public List<Display> Screens = new List<Display>();
        [DataMember] public List<IconItem> Icons = new List<IconItem>();

        public Layout()
        {
        }
    }

    [DataContract]
    public class Plan
    {
        [DataMember] public Layout Target = new Layout();
        [DataMember] public string Error = "";
        [DataMember] public int Moves = 0;
        [DataMember] public int NewCount = 0;

        public Plan()
        {
        }
    }

    [DataContract]
    public class Options
    {
        public const int AppearanceSystem = 0;
        public const int AppearanceLight = 1;
        public const int AppearanceDark = 2;
        public const int AccentTeal = 0;
        public const int AccentIndigo = 1;
        public const int AccentViolet = 2;
        public const int AccentAmber = 3;
        public const int AccentRose = 4;

        [DataMember] public bool Startup = true;
        [DataMember] public int Poll = 10;
        [DataMember] public int Stable = 60;
        [DataMember] public string Hotkey = "Ctrl+Alt+Shift+D";
        [DataMember] public bool Paused = false;
        [DataMember] public int Motion = 1;
        [DataMember] public int Appearance = AppearanceDark;
        [DataMember] public int Accent = AccentViolet;

        [OnDeserializing]
        private void InitializeTheme(StreamingContext context)
        {
            Motion = 1;
            Appearance = AppearanceDark;
            Accent = AccentViolet;
        }

        public Options()
        {
        }

        public static int NormalizeAppearance(int value)
        {
            if (value < AppearanceSystem || value > AppearanceDark)
            {
                return AppearanceSystem;
            }
            return value;
        }

        public static int NormalizeAccent(int value)
        {
            if (value < AccentTeal || value > AccentRose)
            {
                return AccentTeal;
            }
            return value;
        }
    }

    [DataContract]
    public class Profile
    {
        [DataMember] public string Key = "";
        [DataMember] public string Title = "";
        [DataMember] public Layout Saved = new Layout();

        public Profile()
        {
        }
    }

    [DataContract]
    public class Library
    {
        [DataMember] public Options Settings = new Options();
        [DataMember] public Layout Common = null;
        [DataMember] public List<Profile> Profiles = new List<Profile>();
        [DataMember] public List<Layout> History = new List<Layout>();
        [DataMember] public Layout Undo = null;

        public Library()
        {
        }
    }

    public static class Codec
    {
        public static T Copy<T>(T x)
        {
            if (object.ReferenceEquals(x, null))
            {
                return default(T);
            }
            return Decode<T>(Encode<T>(x));
        }

        public static byte[] Encode<T>(T x)
        {
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, x);
                return stream.ToArray();
            }
        }

        public static T Decode<T>(byte[] bytes)
        {
            if (bytes == null)
            {
                return default(T);
            }
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream stream = new MemoryStream(bytes, false))
            {
                return (T)serializer.ReadObject(stream);
            }
        }
    }
}
