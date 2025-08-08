using System.Diagnostics.Metrics;

namespace Limcap.TextSpace {
	public static class TextFileModulator {
		public static void Segregate(string inputFilePath, string outputPath) {
			TextFileModuladorCore.Segregator.Segregate(inputFilePath, outputPath);
		}

		public static void AggregateFromFolder(string inputFolderPath, string outputFilePath, string[] wildcards) {
			TextFileModuladorCore.Aggregator.AggregateFilesFromFolder(inputFolderPath, outputFilePath, wildcards);
		}

		public static void AggregateFromZip(string inputZipPath, string outputFilePath, string[] wildcards) {
			TextFileModuladorCore.Aggregator.AggregateFilesFromFolder(inputZipPath, outputFilePath, wildcards);
		}
	}
}
