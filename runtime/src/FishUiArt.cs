using System;
using System.IO;
using System.Reflection;
using CrusaderDE;
using Noesis;

namespace ByzantineNaval
{
    internal static class FishUiArt
    {
        internal static ImageSource Load(MainViewModel vm,bool hover)
        {
            string name=hover?"ByzantineNaval.FishMarketHover":"ByzantineNaval.FishMarketNormal";
            using(Stream stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if(stream==null)throw new InvalidDataException("Fish UI art missing: "+name);
                using(var buffer=new MemoryStream())
                {stream.CopyTo(buffer);return vm.LoadImageFile(buffer.ToArray()) ?? throw new InvalidDataException("Fish UI art invalid: "+name);}
            }
        }
    }
}
