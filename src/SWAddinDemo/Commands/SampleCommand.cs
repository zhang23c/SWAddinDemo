using System;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using SWAddinDemo.Utils;
using Environment = System.Environment;

namespace SWAddinDemo.Commands
{
    /// <summary>
    /// Handles the sample button click callback.
    /// Method name must match the callback name registered with AddCommandItem2.
    /// </summary>
    public class SampleCommand
    {
        private readonly ISldWorks _swApp;

        public SampleCommand(ISldWorks swApp)
        {
            _swApp = swApp ?? throw new ArgumentNullException(nameof(swApp));
        }

        /// <summary>
        /// Callback method invoked when the sample button is clicked.
        /// This method name is registered via AddCommandItem2's "MethodName" parameter.
        /// SolidWorks uses reflection to find and call this method on the add-in class.
        /// </summary>
        public void OnSampleButtonClick()
        {
            try
            {
                Logger.Log("SampleCommand.OnSampleButtonClick invoked");

                // Show a message to confirm the add-in is working
                string versionInfo = "Unknown";
                try
                {
                    versionInfo = _swApp.RevisionNumber();
                }
                catch { }

                MessageBox.Show(
                    $"SolidWorks Add-in Demo is running!{Environment.NewLine}{Environment.NewLine}" +
                    $"SolidWorks Version: {versionInfo}{Environment.NewLine}" +
                    $"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                    "SWAddinDemo",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                Logger.Log("SampleCommand.OnSampleButtonClick completed successfully");
            }
            catch (Exception ex)
            {
                Logger.LogError("SampleCommand.OnSampleButtonClick failed", ex);
                MessageBox.Show(
                    $"Error: {ex.Message}",
                    "SWAddinDemo Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }
}
