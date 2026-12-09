using System;
using System.Collections.Generic;
using System.IO;
using System.Management;

namespace Platter.Windows
{
    public class DriveItem
    {
        public string Letter;
        public string Model;

        public override string ToString()
        {
            return string.IsNullOrEmpty(Model) ? Letter : Letter + "  " + Model;
        }
    }

    public static class DriveList
    {
        /// <summary>Optical drives with their letters and model names.</summary>
        public static List<DriveItem> Find()
        {
            List<DriveItem> list = new List<DriveItem>();
            try
            {
                using (ManagementObjectSearcher search = new ManagementObjectSearcher("SELECT Drive, Caption FROM Win32_CDROMDrive"))
                {
                    foreach (ManagementObject drive in search.Get())
                    {
                        DriveItem item = new DriveItem();
                        item.Letter = Convert.ToString(drive["Drive"]);
                        item.Model = Convert.ToString(drive["Caption"]);
                        if (!string.IsNullOrEmpty(item.Letter)) list.Add(item);
                    }
                }
            }
            catch (ManagementException) { }

            if (list.Count == 0)
            {
                foreach (DriveInfo info in DriveInfo.GetDrives())
                {
                    if (info.DriveType == DriveType.CDRom)
                    {
                        DriveItem item = new DriveItem();
                        item.Letter = info.Name.Substring(0, 2);
                        list.Add(item);
                    }
                }
            }
            list.Sort(delegate(DriveItem a, DriveItem b) { return string.CompareOrdinal(a.Letter, b.Letter); });
            return list;
        }
    }
}
