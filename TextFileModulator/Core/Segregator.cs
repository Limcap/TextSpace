using System.IO.Compression;
using System.Text;

namespace Limcap.TextSpace.TextFileModuladorCore {
	internal static class Segregator {
		public static void Segregate(string inputFilePath, string outputPath) {
			string currentDirectory = Directory.GetCurrentDirectory();
			string baseOutputPath = outputPath ?? currentDirectory;
			bool createZip = baseOutputPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
			string folderPath = createZip ? Path.Combine(currentDirectory, "temp_split") : baseOutputPath;

			if (createZip && Directory.Exists(folderPath)) {
				Directory.Delete(folderPath, true);
			}

			var dir = Directory.CreateDirectory(folderPath);
			dir.Attributes |= FileAttributes.Hidden;

			using (var inputFileReader = new StreamReader(inputFilePath, Encoding.UTF8)) {
				string line;
				string currentFilePath = null;
				StreamWriter currentFileWriter = null;

				while ((line = inputFileReader.ReadLine()) != null) {
					if (line.StartsWith("# /")) {
						currentFilePath = Path.Combine(folderPath, line.Substring(3).Replace("/", Path.DirectorySeparatorChar.ToString()));
						Directory.CreateDirectory(Path.GetDirectoryName(currentFilePath));
						currentFileWriter?.Dispose();
						currentFileWriter = new StreamWriter(currentFilePath, false, Encoding.UTF8);
					}
					else if (!line.StartsWith("# ")) {
						currentFileWriter?.WriteLine(line);
					}
				}

				currentFileWriter?.Dispose();
			}

			if (createZip) {
				ZipFile.CreateFromDirectory(folderPath, baseOutputPath);
				Directory.Delete(folderPath, true);
			}
		}
	}
}
