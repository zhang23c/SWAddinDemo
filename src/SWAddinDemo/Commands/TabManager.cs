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
            ICommandTab tab = null;
            ICommandTabBox tabBox = null;
            bool committed = false;

            try
            {
                Logger.Log($"Creating tab '{tabTitle}' for document type {docType}...");

                tab = cmdMgr.AddCommandTab(docType, tabTitle);
                if (tab == null)
                {
                    Logger.LogError($"AddCommandTab returned null for docType={docType}");
                    return false;
                }

                Logger.Log($"CommandTab created: '{tabTitle}' for docType={docType}");

                tabBox = tab.AddCommandTabBox();
                if (tabBox == null)
                {
                    Logger.LogError("AddCommandTabBox returned null");
                    return false;
                }

                int[] commandIds = new int[] { commandId };
                int[] commandStyles = new int[] {
                    (int)swCommandTabButtonTextDisplay_e.swCommandTabButton_TextBelow
                };

                bool addResult = tabBox.AddCommands(commandIds, commandStyles);
                Logger.Log($"AddCommands result: {addResult}");
                if (!addResult)
                {
                    return false;
                }

                // 全部成功才纳入托管列表，Dispose 时统一释放。
                _createdTabs.Add(tab);
                _createdBoxes.Add(tabBox);
                committed = true;
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError($"CreateTab failed for docType={docType}", ex);
                return false;
            }
            finally
            {
                // 回滚只针对本次创建的对象，不碰用户原有选项卡。
                if (!committed)
                {
                    Rollback(cmdMgr, ref tab, ref tabBox, docType);
                }
            }
        }

        private void Rollback(ICommandManager cmdMgr, ref ICommandTab tab, ref ICommandTabBox tabBox, int docType)
        {
            // 本次新建的 Tab 连同其中的 Box 一起删除，不碰用户原有选项卡。
            if (tab != null)
            {
                try
                {
                    bool removed = cmdMgr.RemoveCommandTab((CommandTab)tab);
                    Logger.Log($"Rollback: RemoveCommandTab docType={docType} result={removed}");
                }
                catch (Exception ex)
                {
                    Logger.Log($"Rollback RemoveCommandTab failed docType={docType}: {ex.Message}");
                }
            }

            SafeRelease(ref tabBox);
            SafeRelease(ref tab);
        }

        private static void SafeRelease<T>(ref T comObject) where T : class
        {
            if (comObject == null) return;
            try
            {
                Marshal.ReleaseComObject(comObject);
            }
            catch { }
            comObject = null;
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
