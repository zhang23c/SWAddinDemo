using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SWAddinDemo.Utils;

namespace SWAddinDemo.Commands
{
    public class TabManager : IDisposable
    {
        private readonly List<ICommandTab> _createdTabs = new List<ICommandTab>();
        private readonly List<ICommandTabBox> _createdBoxes = new List<ICommandTabBox>();
        private bool _disposed = false;

        public void TrackTab(ICommandTab tab)
        {
            if (tab != null && !_createdTabs.Contains(tab))
            {
                _createdTabs.Add(tab);
            }
        }

        public bool CreateTab(ICommandManager cmdMgr, int commandId, string tabTitle, int docType)
        {
            try
            {
                Logger.Log($"Creating tab '{tabTitle}' for document type {docType}...");

                ICommandTab tab = cmdMgr.AddCommandTab(docType, tabTitle);
                if (tab == null)
                {
                    Logger.LogError($"AddCommandTab returned null for docType={docType}");
                    return false;
                }

                _createdTabs.Add(tab);
                Logger.Log($"CommandTab created: '{tabTitle}' for docType={docType}");

                ICommandTabBox tabBox = tab.AddCommandTabBox();
                if (tabBox == null)
                {
                    Logger.LogError("AddCommandTabBox returned null");
                    return false;
                }

                _createdBoxes.Add(tabBox);

                int[] commandIds = new int[] { commandId };
                int[] commandStyles = new int[] {
                    (int)swCommandTabButtonTextDisplay_e.swCommandTabButton_TextBelow
                };

                bool addResult = tabBox.AddCommands(commandIds, commandStyles);
                Logger.Log($"AddCommands result: {addResult}");
                return addResult;
            }
            catch (Exception ex)
            {
                Logger.LogError($"CreateTab failed for docType={docType}", ex);
                return false;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                Logger.Log("TabManager: Disposing...");
                ReleaseComObjects(_createdBoxes);
                ReleaseComObjects(_createdTabs);
                Logger.Log("TabManager: Dispose completed");
            }
            catch (Exception ex)
            {
                Logger.LogError("TabManager.Dispose error", ex);
            }
        }

        private static void ReleaseComObjects<T>(List<T> items) where T : class
        {
            foreach (var item in items)
            {
                try
                {
                    if (item != null) Marshal.ReleaseComObject(item);
                }
                catch { }
            }
            items.Clear();
        }
    }
}
