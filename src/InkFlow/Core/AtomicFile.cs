using System;
using System.IO;
using System.Threading;

namespace InkFlow.Core
{
    public static class AtomicFile
    {
        public static void Commit(string temporary, string destination, bool overwrite)
        {
            if (!overwrite || !File.Exists(destination)) { File.Move(temporary, destination); return; }
            string backup = Path.Combine(Path.GetDirectoryName(destination), ".inkflow-backup-" + Guid.NewGuid().ToString("N") + ".bak");
            try { Retry(() => File.Replace(temporary, destination, backup)); }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                if (File.Exists(backup))
                {
                    if (!File.Exists(destination))
                    {
                        try { Retry(() => File.Move(backup, destination)); }
                        catch (Exception recovery) when (recovery is IOException || recovery is UnauthorizedAccessException)
                        { throw new IOException("Save failed. The previous file is preserved at " + backup, new AggregateException(failure, recovery)); }
                    }
                    else throw new IOException("Save failed. A recovery copy is preserved at " + backup, failure);
                }
                throw;
            }
            if (File.Exists(backup))
            {
                try { Retry(() => File.Delete(backup)); }
                catch (Exception cleanup) when (cleanup is IOException || cleanup is UnauthorizedAccessException)
                { throw new IOException("The new file was saved, but its temporary backup could not be removed: " + backup, cleanup); }
            }
        }
        private static void Retry(Action operation)
        {
            for (int attempt = 0; ; attempt++)
            {
                try { operation(); return; }
                catch (IOException ex) when (attempt < 6 && Transient(ex.HResult & 0xffff))
                {
                    // Sharing/lock and 1175 leave the original names intact; permissions are never relaxed.
                    Thread.Sleep(25 << attempt);
                }
            }
        }
        private static bool Transient(int error) => error == 32 || error == 33 || error == 1175;
    }
}
