using System;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swpublished;
using SWAddinDemo.Commands;
using SWAddinDemo.Utils;

namespace SWAddinDemo.Core
{
    [ComVisible(true)]
    [Guid("5FBE0ABE-5E00-4726-8B8D-1B181558A93C")]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    [ProgId("SWAddinDemo.SwAddin")]
    public class SwAddin : ISwAddin
    {
        private ISldWorks _swApp;
        private int _addinCookie;
        private CommandManagerSetup _cmdManagerSetup;
        private SampleCommand _sampleCommand;

        public bool ConnectToSW(object ThisSW, int Cookie)
        {
            try
            {
                Logger.ClearLog();
                Logger.Log("========================================");
                Logger.Log("SWAddin.ConnectToSW: Starting...");

                _swApp = (ISldWorks)ThisSW;
                _addinCookie = Cookie;

                Logger.Log($"SolidWorks version: {_swApp.RevisionNumber()}");

                bool registered = _swApp.SetAddinCallbackInfo2(0L, this, _addinCookie);
                Logger.Log($"SetAddinCallbackInfo2 result: {registered}");
                if (!registered)
                {
                    // 回调没注册成功，按钮点击不会触发，不能对外报告加载成功。
                    Logger.LogError("SetAddinCallbackInfo2 failed");
                    CleanupAfterFailedConnect();
                    return false;
                }

                _cmdManagerSetup = new CommandManagerSetup(_swApp, _addinCookie);
                bool cmdResult = _cmdManagerSetup.Initialize();
                Logger.Log($"CommandManagerSetup.Initialize result: {cmdResult}");
                if (!cmdResult)
                {
                    Logger.LogError("CommandManager initialization failed");
                    CleanupAfterFailedConnect();
                    return false;
                }

                _sampleCommand = new SampleCommand(_swApp);

                Logger.Log("SWAddin.ConnectToSW: Completed successfully");
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError("SWAddin.ConnectToSW failed", ex);
                CleanupAfterFailedConnect();
                return false;
            }
        }

        /// <summary>
        /// 初始化失败时统一清理插件自己创建的对象。
        /// _swApp 由 SolidWorks 传入，所有权属于 SolidWorks，插件不释放。
        /// </summary>
        private void CleanupAfterFailedConnect()
        {
            try
            {
                if (_cmdManagerSetup != null)
                {
                    _cmdManagerSetup.Dispose();
                    _cmdManagerSetup = null;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("CommandManager cleanup failed", ex);
            }

            _sampleCommand = null;
        }

        public bool DisconnectFromSW()
        {
            try
            {
                Logger.Log("SWAddin.DisconnectFromSW: Starting...");

                if (_cmdManagerSetup != null)
                {
                    _cmdManagerSetup.Dispose();
                    _cmdManagerSetup = null;
                }

                _sampleCommand = null;

                if (_swApp != null)
                {
                    Marshal.ReleaseComObject(_swApp);
                    _swApp = null;
                }

                Logger.Log("SWAddin.DisconnectFromSW: Completed successfully");
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError("SWAddin.DisconnectFromSW failed", ex);
                return false;
            }
        }

        // Callback invoked by SolidWorks via reflection (method name registered in AddCommandItem2)
        public void OnSampleButtonClick()
        {
            _sampleCommand?.OnSampleButtonClick();
        }
    }
}
