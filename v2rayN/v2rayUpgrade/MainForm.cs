using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;

namespace v2rayUpgrade
{
    public partial class MainForm : Form
    {
        private readonly string defaultFilename = "v2ray-windows.zip";
        private string? fileName;

        public MainForm(string[] args)
        {
            InitializeComponent();

            if (args.Length > 0)
            {
                fileName = Uri.UnescapeDataString(string.Join(" ", args));
            }
            else
            {
                fileName = defaultFilename;
            }
        }

        private void ShowWarn(string message)
        {
            MessageBox.Show(message, "AetherRay Lite Updater",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void btnOK_Click(object sender, EventArgs e)
        {
            string warning =
                "AetherRay Lite 是基于 v2rayN 修改和定制的客户端，并非官方原版。\r\n\r\n" +
                "继续使用此更新功能，程序可能下载并安装官方 v2rayN 更新包，导致当前 AetherRay Lite 被替换，原有品牌标识、界面定制及专属功能可能丢失。\r\n\r\n" +
                "如果希望继续使用 AetherRay Lite，请不要通过此更新器升级，请等待 AetherRay Lite 专用更新包。\r\n\r\n" +
                "是否仍然继续升级？\r\n\r\n" +
                "IMPORTANT\r\n" +
                "AetherRay Lite is a customized client based on v2rayN, not the official original version.\r\n\r\n" +
                "Continuing may download and install the official v2rayN update package, replacing AetherRay Lite and removing its custom branding, interface, and exclusive features.\r\n\r\n" +
                "To keep using AetherRay Lite, please wait for an official AetherRay Lite update package.\r\n\r\n" +
                "Do you still want to continue?";

            DialogResult decision = MessageBox.Show(
                warning,
                "AetherRay Lite - Update Warning",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);

            if (decision != DialogResult.Yes)
            {
                return;
            }
            btnOK.Enabled = false;
            btnClose.Enabled = false;

            string startupPath = Path.GetFullPath(Application.StartupPath);
            string archivePath;

            try
            {
                archivePath = Path.GetFullPath(fileName ?? defaultFilename);
                if (!File.Exists(archivePath))
                {
                    string fallback = Path.Combine(startupPath, defaultFilename);
                    if (File.Exists(fallback))
                        archivePath = fallback;
                    else
                        throw new FileNotFoundException("Update archive was not found.", archivePath);
                }

                CloseMainApplication(startupPath);
                ApplyUpdateTransaction(archivePath, startupPath);

                MessageBox.Show("AetherRay Lite upgrade completed successfully.",
                    "AetherRay Lite Updater", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                ShowWarn("AetherRay Lite upgrade failed. Review the error details below. If rollback was incomplete, "
                    + "the recovery backup has been retained.\n\n" + ex);
                btnOK.Enabled = true;
                btnClose.Enabled = true;
            }
        }

        private static void CloseMainApplication(string startupPath)
        {
            string expectedExe = Path.GetFullPath(Path.Combine(startupPath, "AetherRayLite.exe"));

            foreach (Process process in Process.GetProcessesByName("AetherRayLite"))
            {
                using (process)
                {
                    bool sameExecutable = false;
                    try
                    {
                        string? actualPath = process.MainModule?.FileName;
                        sameExecutable = !string.IsNullOrWhiteSpace(actualPath) &&
                            string.Equals(Path.GetFullPath(actualPath), expectedExe,
                                StringComparison.OrdinalIgnoreCase);
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException(
                            "Cannot verify the running AetherRay Lite process. Run the updater with sufficient permissions.", ex);
                    }

                    if (!sameExecutable)
                        continue;

                    try
                    {
                        if (process.CloseMainWindow() && process.WaitForExit(10000))
                            continue;

                        if (!process.HasExited)
                        {
                            process.Kill();
                            if (!process.WaitForExit(10000))
                                throw new TimeoutException("AetherRay Lite did not exit after the close request.");
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        if (!process.HasExited)
                            throw;
                    }
                }
            }
        }

        private static void ApplyUpdateTransaction(string archivePath, string startupPath)
        {
            string transactionRoot = Path.Combine(Path.GetTempPath(),
                "AetherRayLite_Update_" + Guid.NewGuid().ToString("N"));
            string stageRoot = Path.Combine(transactionRoot, "stage");
            string backupRoot = Path.Combine(transactionRoot, "backup");
            Directory.CreateDirectory(stageRoot);
            Directory.CreateDirectory(backupRoot);

            var appliedFiles = new List<string>();
            var backedUpFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                ExtractToStage(archivePath, stageRoot);

                foreach (string stagedFile in Directory.GetFiles(stageRoot, "*", SearchOption.AllDirectories))
                {
                    string relativePath = Path.GetRelativePath(stageRoot, stagedFile);
                    string destination = GetSafeDestination(startupPath, relativePath);

                    // The updater itself is running. Do not attempt to replace its executable.
                    string updaterExe = Path.GetFullPath(Application.ExecutablePath);
                    if (string.Equals(destination, updaterExe, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string? destinationDirectory = Path.GetDirectoryName(destination);
                    if (string.IsNullOrEmpty(destinationDirectory))
                        throw new InvalidOperationException("Invalid update destination: " + relativePath);

                    EnsureNoReparsePoints(startupPath, destinationDirectory);
                    Directory.CreateDirectory(destinationDirectory);
                    EnsureFileIsNotReparsePoint(destination);

                    if (File.Exists(destination))
                    {
                        string backupPath = GetSafeDestination(backupRoot, relativePath);
                        string? backupDirectory = Path.GetDirectoryName(backupPath);
                        if (string.IsNullOrEmpty(backupDirectory))
                            throw new InvalidOperationException("Invalid backup destination: " + relativePath);

                        Directory.CreateDirectory(backupDirectory);
                        EnsureNoReparsePoints(backupRoot, backupDirectory);
                        EnsureFileIsNotReparsePoint(backupPath);
                        File.Copy(destination, backupPath, true);
                        backedUpFiles.Add(relativePath);
                    }

                    // Record before copying so a partially written destination is also rolled back.
                    appliedFiles.Add(relativePath);
                    File.Copy(stagedFile, destination, true);
                }

                string mainExe = Path.Combine(startupPath, "AetherRayLite.exe");
                if (!File.Exists(mainExe))
                    throw new FileNotFoundException("Updated AetherRay Lite executable was not found.", mainExe);

                ProcessStartInfo restartInfo = new()
                {
                    FileName = mainExe,
                    WorkingDirectory = startupPath,
                    UseShellExecute = false
                };

                if (Process.Start(restartInfo) == null)
                    throw new InvalidOperationException("Windows did not start AetherRay Lite.");
            }
            catch (Exception updateException)
            {
                List<Exception> rollbackErrors = RollBack(
                    startupPath, backupRoot, appliedFiles, backedUpFiles);

                if (rollbackErrors.Count > 0)
                {
                    var errors = new List<Exception> { updateException };
                    errors.AddRange(rollbackErrors);

                    throw new AggregateException(
                        "The update failed and rollback was incomplete. The recovery files were NOT deleted. "
                        + "Preserved transaction directory: " + transactionRoot,
                        errors);
                }

                // Delete temporary data only after every rollback operation has succeeded.
                TryDeleteTransactionDirectory(transactionRoot);
                ExceptionDispatchInfo.Capture(updateException).Throw();
                throw; // Unreachable; required by the compiler.
            }

            // The update and application restart request succeeded. Cleanup failure is non-fatal.
            TryDeleteTransactionDirectory(transactionRoot);
        }

        private static void ExtractToStage(string archivePath, string stageRoot)
        {
            const int maxEntries = 10000;
            const long maxExpandedBytes = 2L * 1024 * 1024 * 1024;
            const int bufferSize = 81920;

            long expandedBytes = 0;
            int entryCount = 0;
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using ZipArchive archive = ZipFile.OpenRead(archivePath);
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (++entryCount > maxEntries)
                    throw new InvalidDataException("The update archive contains too many entries.");

                string normalized = entry.FullName.Replace('\\', '/');
                if (normalized.EndsWith("/", StringComparison.Ordinal))
                    continue;

                const string upstreamRoot = "v2rayN/";
                if (normalized.StartsWith(upstreamRoot, StringComparison.OrdinalIgnoreCase))
                    normalized = normalized.Substring(upstreamRoot.Length);

                if (string.IsNullOrWhiteSpace(normalized))
                    continue;

                // Reject Unix symbolic-link entries instead of extracting them as ordinary files.
                int unixFileType = (entry.ExternalAttributes >> 16) & 0xF000;
                if (unixFileType == 0xA000)
                    throw new InvalidDataException("The update archive contains a symbolic link: " + entry.FullName);

                // The upstream package calls the main executable v2rayN.exe.
                if (string.Equals(normalized, "v2rayN.exe", StringComparison.OrdinalIgnoreCase))
                    normalized = "AetherRayLite.exe";

                string stagePath = GetSafeDestination(stageRoot, normalized);
                string relativePath = Path.GetRelativePath(stageRoot, stagePath);
                if (!seenPaths.Add(relativePath))
                    throw new InvalidDataException("The update archive contains duplicate destination paths: " + relativePath);

                if (entry.Length > maxExpandedBytes - expandedBytes)
                    throw new InvalidDataException("The update archive expands beyond the permitted size.");

                string? stageDirectory = Path.GetDirectoryName(stagePath);
                if (string.IsNullOrEmpty(stageDirectory))
                    throw new InvalidDataException("Invalid staging destination: " + relativePath);

                Directory.CreateDirectory(stageDirectory);

                using Stream input = entry.Open();
                using FileStream output = new(stagePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);

                byte[] buffer = new byte[bufferSize];
                long entryBytes = 0;
                int bytesRead;

                while ((bytesRead = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (bytesRead > maxExpandedBytes - expandedBytes)
                        throw new InvalidDataException("The update archive expands beyond the permitted size.");

                    expandedBytes += bytesRead;
                    entryBytes += bytesRead;
                    output.Write(buffer, 0, bytesRead);
                }

                if (entryBytes != entry.Length)
                    throw new InvalidDataException("The extracted file size does not match the ZIP entry metadata: " + relativePath);
            }
        }

        private static string GetSafeDestination(string root, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                throw new InvalidDataException("The update archive contains an empty file path.");

            string normalized = relativePath.Replace('\\', '/');
            if (normalized.StartsWith("/", StringComparison.Ordinal) ||
                Path.IsPathRooted(normalized) ||
                normalized.Contains(':'))
                throw new InvalidDataException("The update archive contains an unsafe path: " + relativePath);

            string[] segments = normalized.Split('/');
            foreach (string segment in segments)
            {
                if (segment.Length == 0 || segment == "." || segment == "..")
                    throw new InvalidDataException("The update archive contains an unsafe path: " + relativePath);

                if (segment.EndsWith(" ", StringComparison.Ordinal) ||
                    segment.EndsWith(".", StringComparison.Ordinal) ||
                    segment.Any(character => character < 32 || "<>\"|?*".Contains(character)))
                    throw new InvalidDataException("The update archive contains an invalid Windows path: " + relativePath);

                string deviceName = segment.Split('.')[0].TrimEnd(' ', '.');
                if (IsReservedWindowsDeviceName(deviceName))
                    throw new InvalidDataException("The update archive contains a reserved Windows device name: " + relativePath);
            }

            string fullRoot = Path.GetFullPath(root);
            string fullPath = Path.GetFullPath(Path.Combine(fullRoot,
                normalized.Replace('/', Path.DirectorySeparatorChar)));
            string rootPrefix = fullRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The update archive path escapes the installation directory: " + relativePath);

            return fullPath;
        }

        private static bool IsReservedWindowsDeviceName(string name)
        {
            if (name.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("NUL", StringComparison.OrdinalIgnoreCase))
                return true;

            if (name.Length == 4)
            {
                string prefix = name.Substring(0, 3);
                char suffix = name[3];

                if ((prefix.Equals("COM", StringComparison.OrdinalIgnoreCase) ||
                     prefix.Equals("LPT", StringComparison.OrdinalIgnoreCase)) &&
                    suffix >= '1' && suffix <= '9')
                    return true;

                if ((prefix.Equals("COM", StringComparison.OrdinalIgnoreCase) ||
                     prefix.Equals("LPT", StringComparison.OrdinalIgnoreCase)) &&
                    (suffix == '\u00B9' || suffix == '\u00B2' || suffix == '\u00B3'))
                    return true;
            }

            return false;
        }

        private static void EnsureNoReparsePoints(string root, string targetDirectory)
        {
            // Normalize paths without accidentally turning a drive root (for example C:\\) into C:.
            string fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            string fullTarget = Path.GetFullPath(targetDirectory);

            // The installation root must exist and must not itself be a junction or symbolic link.
            FileAttributes rootAttributes;
            try
            {
                rootAttributes = File.GetAttributes(fullRoot);
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                throw new InvalidDataException("The installation directory does not exist.", ex);
            }

            if ((rootAttributes & FileAttributes.Directory) == 0 ||
                (rootAttributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException(
                    "The installation directory is a reparse point or is not a directory.");
            }

            string rootPrefix = Path.EndsInDirectorySeparator(fullRoot)
                ? fullRoot
                : fullRoot + Path.DirectorySeparatorChar;

            if (!fullTarget.Equals(fullRoot, StringComparison.OrdinalIgnoreCase) &&
                !fullTarget.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "The update destination is outside the installation directory.");
            }

            if (fullTarget.Equals(fullRoot, StringComparison.OrdinalIgnoreCase))
                return;

            string relative = Path.GetRelativePath(fullRoot, fullTarget);
            string current = fullRoot;

            foreach (string segment in relative.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, segment);

                FileAttributes attributes;
                try
                {
                    // Do not use Directory.Exists here: it can report false for dangling links.
                    attributes = File.GetAttributes(current);
                }
                catch (FileNotFoundException)
                {
                    // A not-yet-created destination directory is allowed.
                    break;
                }
                catch (DirectoryNotFoundException)
                {
                    // A not-yet-created destination directory is allowed.
                    break;
                }

                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidDataException(
                        "The update destination contains a directory reparse point: " + current);
                }

                if ((attributes & FileAttributes.Directory) == 0)
                {
                    throw new InvalidDataException(
                        "The update destination component is not a directory: " + current);
                }
            }
        }

        private static void EnsureFileIsNotReparsePoint(string path)
        {
            FileAttributes attributes;

            try
            {
                // Query the path directly instead of relying on File.Exists, which can hide
                // inaccessible paths and some dangling-link cases.
                attributes = File.GetAttributes(path);
            }
            catch (FileNotFoundException)
            {
                // A destination file that does not exist yet is allowed.
                return;
            }
            catch (DirectoryNotFoundException)
            {
                // A destination file whose parent has not been created yet is allowed.
                return;
            }

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException(
                    "The update destination is a reparse point: " + path);
            }

            if ((attributes & FileAttributes.Directory) != 0)
            {
                throw new InvalidDataException(
                    "The update destination is a directory, not a file: " + path);
            }
        }

        private static List<Exception> RollBack(string startupPath, string backupRoot,
            List<string> appliedFiles, HashSet<string> backedUpFiles)
        {
            var errors = new List<Exception>();

            foreach (string relativePath in appliedFiles.AsEnumerable().Reverse())
            {
                try
                {
                    string destination = GetSafeDestination(startupPath, relativePath);
                    string? destinationDirectory = Path.GetDirectoryName(destination);
                    if (string.IsNullOrEmpty(destinationDirectory))
                        throw new InvalidOperationException("Invalid rollback destination: " + relativePath);

                    EnsureNoReparsePoints(startupPath, destinationDirectory);
                    EnsureFileIsNotReparsePoint(destination);

                    if (backedUpFiles.Contains(relativePath))
                    {
                        string backup = GetSafeDestination(backupRoot, relativePath);
                        if (!File.Exists(backup))
                            throw new FileNotFoundException("A required rollback backup is missing.", backup);

                        Directory.CreateDirectory(destinationDirectory);
                        File.Copy(backup, destination, true);
                    }
                    else if (File.Exists(destination))
                    {
                        File.Delete(destination);
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(new IOException("Failed to restore update file: " + relativePath, ex));
                }
            }

            return errors;
        }

        private static void TryDeleteTransactionDirectory(string transactionRoot)
        {
            try
            {
                if (Directory.Exists(transactionRoot))
                    Directory.Delete(transactionRoot, true);
            }
            catch
            {
                // Cleanup failure must not remove the only remaining recovery copy or mask the update result.
            }
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            Close();
        }

        public static string GetExePath() => Application.ExecutablePath;
        public static string StartupPath() => Application.StartupPath;

        public static string GetPath(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return StartupPath();

            return Path.GetFullPath(Path.Combine(StartupPath(), fileName));
        }
    }
}
