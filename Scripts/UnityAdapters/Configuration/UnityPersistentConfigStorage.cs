using System;
using System.IO;
using System.Text;
using GeoSim.Configuration;
using UnityEngine;

namespace GeoSim.UnityAdapters.Configuration
{
    /// <summary>
    /// Stores configuration below Unity's persistent data directory.
    /// </summary>
    public sealed class UnityPersistentConfigStorage : IConfigStorage
    {
        private readonly string _relativeDirectory;
        private readonly string _fileName;
        private readonly object _writeLock = new object();

        /// <summary>
        /// Initializes storage with a safe relative directory and file name.
        /// </summary>
        /// <param name="relativeDirectory">Relative directory below persistentDataPath.</param>
        /// <param name="fileName">File name, without directory components.</param>
        /// <exception cref="ArgumentException">A path is rooted or escapes the persistent directory.</exception>
        public UnityPersistentConfigStorage(string relativeDirectory, string fileName)
        {
            if (string.IsNullOrWhiteSpace(relativeDirectory) || Path.IsPathRooted(relativeDirectory))
            {
                throw new ArgumentException("A non-empty relative directory is required.", nameof(relativeDirectory));
            }

            if (string.IsNullOrWhiteSpace(fileName)
                || Path.IsPathRooted(fileName)
                || !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
            {
                throw new ArgumentException("A file name without path components is required.", nameof(fileName));
            }

            _relativeDirectory = relativeDirectory;
            _fileName = fileName;
        }

        /// <inheritdoc />
        public bool Exists()
        {
            return File.Exists(ResolvePath());
        }

        /// <inheritdoc />
        public string ReadAllText()
        {
            return File.ReadAllText(ResolvePath(), Encoding.UTF8);
        }

        /// <inheritdoc />
        public void WriteAtomically(string jsonText)
        {
            if (jsonText == null)
            {
                throw new ArgumentNullException(nameof(jsonText));
            }

            lock (_writeLock)
            {
                string destination = ResolvePath();
                string directory = Path.GetDirectoryName(destination);
                Directory.CreateDirectory(directory);
                string temporaryPath = destination + ".tmp";

                try
                {
                    File.WriteAllText(temporaryPath, jsonText, new UTF8Encoding(false));
                    if (File.Exists(destination))
                    {
                        File.Replace(temporaryPath, destination, null);
                    }
                    else
                    {
                        File.Move(temporaryPath, destination);
                    }
                }
                catch
                {
                    if (File.Exists(temporaryPath))
                    {
                        File.Delete(temporaryPath);
                    }

                    throw;
                }
            }
        }

        private string ResolvePath()
        {
            string root = Path.GetFullPath(Application.persistentDataPath);
            string combined = Path.GetFullPath(Path.Combine(root, _relativeDirectory, _fileName));
            string rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? root
                : root + Path.DirectorySeparatorChar;
            if (!combined.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The configuration path must remain below persistentDataPath.");
            }

            return combined;
        }
    }
}
