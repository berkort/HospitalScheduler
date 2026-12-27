using System;
using System.IO;

namespace HospitalScheduler.Storage;

// Zapisuje udalosti jednotlivych vlaken do samostatnych souboru s okamzitym ulozenim na disk
public class CrashLogger : IDisposable
{
    private readonly object _writeLock = new object();
    private readonly FileStream _fileStream;
    private readonly StreamWriter _writer;
    private bool _isDisposed = false;

    public CrashLogger(int workerId, string logDirectory = "logs")
    {
        if (!Directory.Exists(logDirectory))
        {
            Directory.CreateDirectory(logDirectory);
        }

        string filePath = Path.Combine(logDirectory, "worker_" + workerId + ".log");
        _fileStream = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.Read);
        _writer = new StreamWriter(_fileStream);
    }

    public void LogEvent(string eventType, string message)
    {
        lock (_writeLock)
        {
            if (_isDisposed)
            {
                return;
            }

            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string line = "[" + timestamp + "] [" + eventType + "] " + message;

            _writer.WriteLine(line);
            _writer.Flush();
            // Vynuti fyzicky zapis z cache OS na disk (ochrana pri padu OS)
            _fileStream.Flush(flushToDisk: true);
        }
    }

    public void Dispose()
    {
        lock (_writeLock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _writer.Dispose();
            _fileStream.Dispose();
        }
    }
}
