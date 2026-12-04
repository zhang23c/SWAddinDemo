using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SWAddinDemo.Utils;

namespace SWAddinDemo.Commands
{
    public class CommandManagerSetup : IDisposable
    {
        private readonly ISldWorks _swApp;
        private readonly int _cookie;
        private ICommandManager _cmdMgr;
        private ICommandGroup _cmdGroup;
        private readonly TabManager _tabManager;

        private const int CommandGroupId = 98765;
        private const string CommandGroupName = "SWAddinDemo";
        private const string TabTitle = "AI Plugin Demo";
        private const int SampleButtonIndex = 0;
        private const string SampleButtonCallback = "OnSampleButtonClick";

        private static readonly int[] AllDocTypes = new int[]
        {
            (int)swDocumentTypes_e.swDocPART,
            (int)swDocumentTypes_e.swDocASSEMBLY,
            (int)swDocumentTypes_e.swDocDRAWING
        };

        private int _sampleButtonItemIndex = -1;   // AddCommandItem2 返回的组内索引
        private int _sampleButtonCommandId = -1;   // get_CommandID 返回的真实 CommandID
        private bool _disposed = false;
        private string _smallIconPath;
        private string _largeIconPath;

        public CommandManagerSetup(ISldWorks swApp, int cookie)
        {
            _swApp = swApp ?? throw new ArgumentNullException(nameof(swApp));
            _cookie = cookie;
            _tabManager = new TabManager();
        }

        public bool Initialize()
        {
            try
            {
                Logger.Log("CommandManagerSetup.Initialize: Starting...");

                _cmdMgr = _swApp.GetCommandManager(_cookie);
                if (_cmdMgr == null)
                {
                    Logger.LogError("GetCommandManager returned null");
                    return false;
                }

                RemoveExistingGroup();
                RemoveExistingTabs();

                if (!CreateCommandGroup())
                {
                    Logger.LogError("Failed to create CommandGroup");
                    return false;
                }

                if (!AddCommandItems())
                {
                    Logger.LogError("Failed to add command items");
                    return false;
                }

                if (!ActivateCommandGroup())
                {
                    Logger.LogError("Failed to activate CommandGroup");
                    return false;
                }

                if (!ResolveCommandIds())
                {
                    Logger.LogError("Failed to resolve command ID");
                    return false;
                }

                int tabSuccessCount = CreateTabs();
                if (tabSuccessCount == 0)
                {
                    Logger.LogError("Failed to create tabs for all document types");
                    return false;
                }
                if (tabSuccessCount < AllDocTypes.Length)
                {
                    Logger.Log($"CreateTabs partial success: {tabSuccessCount}/{AllDocTypes.Length}");
                }

                Logger.Log("CommandManagerSetup.Initialize: Completed successfully");
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError("CommandManagerSetup.Initialize failed", ex);
                return false;
            }
        }

        private bool SetupIcons()
        {
            try
            {
                // 用 GUID 隔离临时目录，避免多个插件实例互相覆盖图标文件。
                string tempDir = Path.Combine(
                    Path.GetTempPath(),
                    "SWAddinDemo_Icons_" + Guid.NewGuid().ToString("N"));

                Directory.CreateDirectory(tempDir);

                _smallIconPath = Path.Combine(tempDir, "icons_small.bmp");
                _largeIconPath = Path.Combine(tempDir, "icons_large.bmp");

                CreateIconStrip(_smallIconPath, 16, 16, Color.SteelBlue);
                CreateIconStrip(_largeIconPath, 24, 24, Color.SteelBlue);

                if (!File.Exists(_smallIconPath) || !File.Exists(_largeIconPath))
                {
                    Logger.LogError("Icon files were not generated");
                    return false;
                }

                _cmdGroup.SmallIconList = _smallIconPath;
                _cmdGroup.LargeIconList = _largeIconPath;

                Logger.Log($"Icons set: small={_smallIconPath}, large={_largeIconPath}");
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError("SetupIcons failed", ex);
                return false;
            }
        }

        private void CreateIconStrip(string filePath, int iconWidth, int iconHeight, Color fillColor)
        {
            using (Bitmap bmp = new Bitmap(iconWidth, iconHeight, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(fillColor);

                    using (Font font = new Font("Arial", iconWidth >= 24 ? 10f : 7f, FontStyle.Bold))
                    using (Brush textBrush = new SolidBrush(Color.White))
                    {
                        SizeF textSize = g.MeasureString("AI", font);
                        g.DrawString("AI", font, textBrush,
                            (bmp.Width - textSize.Width) / 2f,
                            (bmp.Height - textSize.Height) / 2f);
                    }

                    using (Pen pen = new Pen(Color.White, 1f))
                    {
                        g.DrawRectangle(pen, 0, 0, bmp.Width - 1, bmp.Height - 1);
                    }
                }

                bmp.Save(filePath, ImageFormat.Bmp);
            }
        }

        private void RemoveExistingGroup()
        {
            try
            {
                int removeResult = _cmdMgr.RemoveCommandGroup2(CommandGroupId, true);
                Logger.Log($"RemoveCommandGroup2({CommandGroupId}) result={removeResult}");
            }
            catch (Exception ex)
            {
                // Group 不存在时也会抛异常，记录但不中断初始化。
                Logger.Log($"RemoveExistingGroup: {ex.Message}");
            }
        }

        private void RemoveExistingTabs()
        {
            foreach (int docType in AllDocTypes)
            {
                ICommandTab oldTab = null;
                try
                {
                    oldTab = _cmdMgr.GetCommandTab(docType, TabTitle);
                    if (oldTab != null)
                    {
                        bool removed = _cmdMgr.RemoveCommandTab((CommandTab)oldTab);
                        Logger.Log($"Removed existing tab '{TabTitle}' for docType={docType}: result={removed}");
                    }
                }
                catch (Exception ex)
                {
                    Logger.Log($"RemoveExistingTabs docType={docType}: {ex.Message}");
                }
                finally
                {
                    if (oldTab != null) Marshal.ReleaseComObject(oldTab);
                }
            }
        }

        private bool CreateCommandGroup()
        {
            try
            {
                int err = 0;
                _cmdGroup = _cmdMgr.CreateCommandGroup2(
                    CommandGroupId, CommandGroupName, "AI Plugin Demo Tools",
                    "SolidWorks Add-in Demo", -1, true, ref err);

                if (_cmdGroup == null)
                {
                    Logger.LogError($"CreateCommandGroup2 returned null, error code: {err}");
                    return false;
                }

                // 某些错误码下返回非 null 对象，但后续 Activate 会抛异常。
                Logger.Log($"CreateCommandGroup2: err={err}");
                if (err != 0)
                {
                    Logger.LogError($"CreateCommandGroup2 reported error code {err}");
                    return false;
                }

                _cmdGroup.HasToolbar = true;
                _cmdGroup.HasMenu = true;

                if (!SetupIcons())
                {
                    Logger.LogError("Icon setup failed");
                    return false;
                }

                Logger.Log($"CommandGroup created: Name={_cmdGroup.Name}");
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError("CreateCommandGroup failed", ex);
                return false;
            }
        }

        private bool AddCommandItems()
        {
            try
            {
                // Sign: (Name, Position, HintString, ToolTip, ImageListIndex,
                //        CallbackFunction, EnableMethod, UserID, MenuTBOption)
                // UserID 是自定义 ID（0 = 不用）；按钮类型在最后的 MenuTBOption。
                int cmdIndex = _cmdGroup.AddCommandItem2(
                    "Test Button",
                    SampleButtonIndex,
                    "Click to test the add-in",
                    "Test the SolidWorks add-in functionality",
                    0,
                    SampleButtonCallback,
                    "",
                    0,
                    (int)(swCommandItemType_e.swToolbarItem | swCommandItemType_e.swMenuItem));

                Logger.Log($"AddCommandItem2: itemIndex={cmdIndex}");
                if (cmdIndex < 0) return false;

                _sampleButtonItemIndex = cmdIndex;
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError("AddCommandItems failed", ex);
                return false;
            }
        }

        private bool ActivateCommandGroup()
        {
            try
            {
                bool result = _cmdGroup.Activate();
                Logger.Log($"CommandGroup.Activate result: {result}");
                return result;
            }
            catch (Exception ex)
            {
                Logger.LogError("ActivateCommandGroup failed", ex);
                return false;
            }
        }

        private bool ResolveCommandIds()
        {
            try
            {
                // get_CommandID 接收的是 AddCommandItem2 返回的 itemIndex，不是 UserID。
                if (_sampleButtonItemIndex < 0)
                {
                    Logger.LogError("No item index from AddCommandItem2");
                    return false;
                }

                _sampleButtonCommandId = _cmdGroup.get_CommandID(_sampleButtonItemIndex);
                Logger.Log($"Resolved command ID for itemIndex={_sampleButtonItemIndex}: {_sampleButtonCommandId}");
                return _sampleButtonCommandId >= 0;
            }
            catch (Exception ex)
            {
                Logger.LogError("ResolveCommandIds failed", ex);
                return false;
            }
        }

        private int CreateTabs()
        {
            int successCount = 0;
            try
            {
                if (_sampleButtonCommandId < 0)
                {
                    Logger.LogError("Cannot create tabs: command ID not resolved");
                    return 0;
                }

                foreach (int docType in AllDocTypes)
                {
                    if (EnsureTabExists(_cmdMgr, _sampleButtonCommandId, TabTitle, docType))
                        successCount++;
                    else
                        Logger.LogError($"CreateTabs failed for docType={docType}");
                }
                return successCount;
            }
            catch (Exception ex)
            {
                Logger.LogError("CreateTabs failed", ex);
                return successCount;
            }
        }

        private bool EnsureTabExists(ICommandManager cmdMgr, int commandId, string tabTitle, int docType)
        {
            // Always delete-then-recreate to avoid button duplication (指南4.3/13.9)
            ICommandTab oldTab = null;
            try
            {
                oldTab = cmdMgr.GetCommandTab(docType, tabTitle);
                if (oldTab != null)
                {
                    cmdMgr.RemoveCommandTab((CommandTab)oldTab);
                    Logger.Log($"Removed existing tab '{tabTitle}' for docType={docType}");
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"RemoveExistingTab docType={docType}: {ex.Message}");
            }
            finally
            {
                if (oldTab != null) Marshal.ReleaseComObject(oldTab);
            }

            return _tabManager.CreateTab(cmdMgr, commandId, tabTitle, docType);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                Logger.Log("CommandManagerSetup: Disposing...");

                if (_cmdMgr != null && _cmdGroup != null)
                {
                    try
                    {
                        _cmdMgr.RemoveCommandGroup2(CommandGroupId, true);
                        Logger.Log("CommandGroup removed successfully");
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError("Failed to remove CommandGroup during dispose", ex);
                    }
                }

                _tabManager?.Dispose();

                if (_cmdGroup != null)
                {
                    Marshal.ReleaseComObject(_cmdGroup);
                    _cmdGroup = null;
                }

                if (_cmdMgr != null)
                {
                    Marshal.ReleaseComObject(_cmdMgr);
                    _cmdMgr = null;
                }

                CleanupTempIcons();

                Logger.Log("CommandManagerSetup: Dispose completed");
            }
            catch (Exception ex)
            {
                Logger.LogError("CommandManagerSetup.Dispose error", ex);
            }
        }

        private void CleanupTempIcons()
        {
            try
            {
                string tempDir = null;
                if (_smallIconPath != null && File.Exists(_smallIconPath))
                {
                    tempDir = Path.GetDirectoryName(_smallIconPath);
                    File.Delete(_smallIconPath);
                }
                if (_largeIconPath != null && File.Exists(_largeIconPath))
                {
                    File.Delete(_largeIconPath);
                }
                if (tempDir != null && Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, false);
                }
            }
            catch { }
        }
    }
}
