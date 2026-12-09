using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace QingRunEyeCare
{
    internal static class Program
    {
        [STAThread]
        internal static void Main(string[] args)
        {
            bool restoreRequested = HasArgument(args, "--restore");
            bool diagnoseRequested = HasArgument(args, "--diagnose");
            bool selfTestRequested = HasArgument(args, "--self-test");
            bool silent = HasArgument(args, "--silent");

            if (diagnoseRequested)
            {
                string diagnostic = GammaEngine.RunDiagnostic();
                bool written = WriteResult(args, "diagnostic.txt", diagnostic);
                Environment.ExitCode = !written
                    ? 3
                    : (diagnostic.StartsWith("PASS:", StringComparison.Ordinal) ? 0 : 2);
                return;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\QingRunEyeCare.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    bool notified;
                    if (restoreRequested)
                    {
                        bool restored;
                        notified = NativeMethods.NotifyRestoreRequested(out restored);
                        if (notified && !restored)
                        {
                            Environment.ExitCode = 2;
                            if (!silent)
                            {
                                MessageBox.Show(
                                    "主窗口未能完成恢复。请查看主窗口状态；恢复记录会保留，以便再次尝试。",
                                    "恢复未完成",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                            }
                            return;
                        }
                    }
                    else
                    {
                        notified = NativeMethods.NotifyExistingInstance();
                    }
                    if (!notified)
                    {
                        if (!silent)
                        {
                            MessageBox.Show(
                                "程序已在运行，但暂时无法联系主窗口。请从任务栏托盘打开“清润护眼”并点击“恢复原色”。",
                                "清润护眼",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);
                        }
                        Environment.ExitCode = 2;
                    }
                    else if (restoreRequested && RescueStore.Exists)
                    {
                        Environment.ExitCode = 2;
                        if (!silent)
                        {
                            MessageBox.Show(
                                "现有窗口未能完成恢复。恢复记录已保留，请打开主窗口重试。",
                                "恢复未完成",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);
                        }
                    }
                    return;
                }

                if (selfTestRequested)
                {
                    string result = GammaEngine.RunSelfTest();
                    bool written = WriteResult(args, "self-test.txt", result);
                    if (!silent)
                    {
                        MessageBox.Show(
                            result,
                            "清润护眼自检",
                            MessageBoxButtons.OK,
                            result.StartsWith("PASS:", StringComparison.Ordinal)
                                ? MessageBoxIcon.Information
                                : MessageBoxIcon.Warning);
                    }
                    Environment.ExitCode = !written
                        ? 3
                        : (result.StartsWith("PASS:", StringComparison.Ordinal) ? 0 : 2);
                    mutex.ReleaseMutex();
                    return;
                }

                if (restoreRequested)
                {
                    string restoreMessage;
                    bool restored = GammaEngine.RestoreFromRescue(out restoreMessage);
                    if (!silent)
                    {
                        MessageBox.Show(
                            restoreMessage,
                            "清润护眼",
                            MessageBoxButtons.OK,
                            restored ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    }
                    Environment.ExitCode = restored ? 0 : 2;
                    mutex.ReleaseMutex();
                    return;
                }

                string recoveryMessage;
                bool recovered = GammaEngine.RecoverPreviousRun(out recoveryMessage);

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
                {
                    MainForm.EmergencyRestore();
                    MessageBox.Show(
                        "程序遇到异常，已尝试恢复原始屏幕色彩。\r\n\r\n" + e.Exception.Message,
                        "清润护眼",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate
                {
                    MainForm.EmergencyRestore();
                };

                Application.Run(new MainForm(recovered, recoveryMessage));
                mutex.ReleaseMutex();
            }
        }

        private static bool WriteResult(string[] args, string defaultFileName, string content)
        {
            string output = GetArgumentValue(args, "--output");
            if (string.IsNullOrWhiteSpace(output))
            {
                output = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, defaultFileName);
            }

            try
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(output));
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                File.WriteAllText(output, content);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool HasArgument(string[] args, string value)
        {
            foreach (string argument in args)
            {
                if (string.Equals(argument, value, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetArgumentValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return "";
        }
    }
}
