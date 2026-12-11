using System;
using System.IO;
using System.Text;

namespace Aethelgard.Systems
{

    /// <summary>
    /// Атомарная запись текстовых файлов: пишем во временный файл, сбрасываем
    /// буферы на диск и подменяем целевой файл через File.Replace/Move.
    ///
    /// Единая точка для SP- и MP-сейвов: раньше в SaveSystem и GameCore были
    /// две почти одинаковые реализации, причём обе делали лишний File.Copy
    /// перед File.Replace (Replace умеет создавать .bak сам).
    /// </summary>
    public static class AtomicFile
    {
        /// <summary>
        /// Записать <paramref name="contents"/> в <paramref name="path"/> атомарно.
        /// При <paramref name="keepBackup"/> предыдущая версия сохраняется как
        /// <c>path.bak</c> силами File.Replace.
        /// </summary>
        public static void WriteAllText(string path, string contents, bool keepBackup = false)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("Путь не задан.", nameof(path));

            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string tmp = path + ".tmp";
            using (var stream = new FileStream(
                tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(contents);
                writer.Flush();
                // fsync: содержимое должно оказаться на диске до подмены,
                // иначе после отключения питания возможен пустой/битый файл.
                try { stream.Flush(true); } catch { /* не все ФС поддерживают */ }
            }

            if (File.Exists(path))
                File.Replace(tmp, path, keepBackup ? path + ".bak" : null);
            else
                File.Move(tmp, path);
        }
    }
}
