using LumiSoft.Net.IMAP;
using LumiSoft.Net.IMAP.Client;
using LumiSoft.Net.IO;
using System.Diagnostics;

namespace ImapMigrator 
{
    enum ImapSecurity
    {
        None,
        Tls,
        StartTls
    }

    class ImapConnectionSettings
    {
        public string Host { get; set; } = "";
        public int Port { get; set; }
        public string UserName { get; set; } = "";
        public string Password { get; set; } = "";
        public ImapSecurity Security { get; set; }
    }

    internal class Program
    {
        static int Main(string[] args)
        {
            if (args.Length == 0) {
                PrintUsage();
                return 1;
            }

            try {
                var source = ParseConnection(args, "src");
                var target = ParseConnection(args, "dst");

                var sourceFolders = GetValues(args, "--src-folder");
                var excludedFolders = GetValues(args, "--exclude-folder");

                Console.WriteLine("Source:");
                Console.WriteLine($"  Host     : {source.Host}");
                Console.WriteLine($"  Port     : {source.Port}");
                Console.WriteLine($"  User     : {source.UserName}");
                Console.WriteLine($"  Security : {source.Security}");

                Console.WriteLine();

                Console.WriteLine("Target:");
                Console.WriteLine($"  Host     : {target.Host}");
                Console.WriteLine($"  Port     : {target.Port}");
                Console.WriteLine($"  User     : {target.UserName}");
                Console.WriteLine($"  Security : {target.Security}");

                Console.WriteLine();

                if (sourceFolders.Count > 0) {
                    Console.WriteLine("Source folders:");

                    foreach (var folder in sourceFolders)
                        Console.WriteLine($"  {folder}");

                    Console.WriteLine();
                }

                if (excludedFolders.Count > 0) {
                    Console.WriteLine("Excluded folders:");

                    foreach (var folder in excludedFolders)
                        Console.WriteLine($"  {folder}");

                    Console.WriteLine();
                }

                Console.WriteLine("Starting migration...");

                using IMAP_Client imapSource = new IMAP_Client();
                Console.WriteLine($"Connecting to source IMAP {source.Host}:{source.Port} ");
                imapSource.Connect(
                    null,
                    source.Host,
                    source.Port,
                    System.Net.Sockets.AddressFamily.Unspecified,
                    source.Security == ImapSecurity.Tls,
                    null);

                if(source.Security == ImapSecurity.StartTls) {
                    imapSource.StartTls(null);
                }

                imapSource.Capability();
                imapSource.Authenticate(imapSource.AuthGetStrongestMethod(source.UserName, source.Password));

                using IMAP_Client imapTarget = new IMAP_Client();
                Console.WriteLine($"Connecting to target IMAP {target.Host}:{target.Port} ");
                imapTarget.Connect(
                    null,
                    target.Host,
                    target.Port,
                    System.Net.Sockets.AddressFamily.Unspecified,
                    target.Security == ImapSecurity.Tls,
                    null);

                if(target.Security == ImapSecurity.StartTls) {
                    imapTarget.StartTls(null);
                }

                imapTarget.Capability();
                imapTarget.Authenticate(imapTarget.AuthGetStrongestMethod(target.UserName, target.Password));

                var foldersToCopy = imapSource
                    .Folders()
                    .Where(f =>
                        sourceFolders.Count == 0 ||
                        sourceFolders.Contains(
                            f.FolderName,
                            StringComparer.OrdinalIgnoreCase))
                    .Where(f =>
                        !excludedFolders.Contains(
                            f.FolderName,
                            StringComparer.OrdinalIgnoreCase))
                    .ToList();

                var targetFolders = imapTarget
                    .Folders()
                    .Select(x => x.FolderName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                int totalCopied = 0;
                int totalFailed = 0;
                var totalStopwatch = Stopwatch.StartNew();
                foreach (var folder in foldersToCopy) {
                    var folderStopwatch = Stopwatch.StartNew();

                    if (targetFolders.Add(folder.FolderName)) {
                        Console.WriteLine($"Creating folder {folder.FolderName}");
                        imapTarget.FolderCreate(folder.FolderName);
                    }

                    imapSource.FolderSelect(folder.FolderName);
                    var msgSet = imapSource.SelectedFolder!.CreateMessageSet(false, IMAP_t_SeqSet.Parse("1:*"), false, false, false);

                    Console.WriteLine();
                    Console.WriteLine(
                        $"Copying folder {folder.FolderName} ({msgSet.Count} messages)");

                    int copied = 0;
                    int failed = 0;
                    foreach(var msg in msgSet) {
                        using MemoryStreamEx tmpStream = new MemoryStreamEx();
                        try {                            
                            msg.ToStream(tmpStream);
                            tmpStream.Position = 0;

                            imapTarget.MessageAppend(folder.FolderName, msg.Flags, msg.InternalDate, tmpStream, tmpStream.Length);

                            copied++;

                            if ((copied % 100) == 0 || copied == msgSet.Count) {
                                Console.WriteLine($"{folder.FolderName}: {copied}/{msgSet.Count}");
                            }
                        }
                        catch (IMAP_ClientException ex) {
                            try {
                                Directory.CreateDirectory(Path.Combine("Failed", source.UserName, folder.FolderName));

                                using var fs = File.Create(
                                    Path.Combine(
                                        "Failed",
                                        source.UserName,
                                        folder.FolderName,
                                        $"UID_{msg.Uid}.eml"));

                                tmpStream.Position = 0;
                                tmpStream.CopyTo(fs);
                            }
                            catch {
                            }

                            Console.WriteLine(
                                $"ERROR folder='{folder.FolderName}' uid={msg.Uid}: {ex.Message}");

                            failed++;
                        }
                    }
                    totalCopied += copied;
                    totalFailed += failed;

                    folderStopwatch.Stop();

                    double rate = copied / folderStopwatch.Elapsed.TotalSeconds;

                    Console.WriteLine();
                    Console.WriteLine(
                        $"Folder '{folder.FolderName}' copied {copied} messages, " +
                        $"{failed} failed, " +
                        $"in {folderStopwatch.Elapsed.TotalSeconds:F1}s " +
                        $"({rate:F1} msg/s)");
                }

                totalStopwatch.Stop();

                Console.WriteLine();
                Console.WriteLine(
                    $"Migration completed. " +
                    $"Copied={totalCopied}, " +
                    $"Failed={totalFailed}, " +
                    $"Time={totalStopwatch.Elapsed.TotalSeconds:F1}s");

                return 0;
            }
            catch (Exception ex) {
                Console.WriteLine("ERROR: " + ex.Message);
                Console.WriteLine();
                PrintUsage();
                return 1;
            }
        }

        static ImapConnectionSettings ParseConnection(string[] args, string prefix)
        {
            return new ImapConnectionSettings
            {
                Host = GetRequired(args, $"--{prefix}-host"),
                Port = int.Parse(GetRequired(args, $"--{prefix}-port")),
                UserName = GetRequired(args, $"--{prefix}-user"),
                Password = GetRequired(args, $"--{prefix}-pass"),
                Security = Enum.Parse<ImapSecurity>(
                    GetRequired(args, $"--{prefix}-security"),
                    true)
            };
        }

        static string GetRequired(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }

            throw new ArgumentException($"Missing argument: {name}");
        }

        static List<string> GetValues(string[] args, string name)
        {
            var values = new List<string>();

            for (int i = 0; i < args.Length - 1; i++) {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    values.Add(args[i + 1]);
            }

            return values;
        }

        static void PrintUsage()
        {
            Console.WriteLine("ImapMigrator");
            Console.WriteLine();
            Console.WriteLine("Required arguments:");
            Console.WriteLine();

            Console.WriteLine("  --src-host HOST");
            Console.WriteLine("  --src-port PORT");
            Console.WriteLine("  --src-user USER");
            Console.WriteLine("  --src-pass PASSWORD");
            Console.WriteLine("  --src-security None|Tls|StartTls");
            Console.WriteLine();

            Console.WriteLine("  --dst-host HOST");
            Console.WriteLine("  --dst-port PORT");
            Console.WriteLine("  --dst-user USER");
            Console.WriteLine("  --dst-pass PASSWORD");
            Console.WriteLine("  --dst-security None|Tls|StartTls");
            Console.WriteLine();

            Console.WriteLine("Optional arguments:");
            Console.WriteLine();

            Console.WriteLine("  --src-folder FOLDER");
            Console.WriteLine("      Copy only specified folder(s)");
            Console.WriteLine();

            Console.WriteLine("  --exclude-folder FOLDER");
            Console.WriteLine("      Exclude folder(s) from migration");
            Console.WriteLine();
        }
    }
}
