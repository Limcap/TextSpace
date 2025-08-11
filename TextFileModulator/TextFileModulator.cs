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


		/// <summary>
		/// Separa um array de wildpaths em dois, um de inclusão e outro de exclusão.
		/// Qualquer wildpath iniciado por `!` é considerado de exclusão.
		/// </summary>
		internal static (string[] includeWildpaths, string[] excludeWildpaths) NormalizeWildpaths(string[] wildpaths) {
			// Separa os wildcards de inclusão e exclusão
			var includeWildpaths = wildpaths
				.Where(static w => !w.StartsWith('!'))
				.Select(w => NormalizeWildpath(w))
				.ToArray();
			var excludeWildpaths = wildpaths
				.Where(static w => w.StartsWith('!'))
				.Select(static w => w[1..]) // Remove o caractere '!' do início
				.Select(w => NormalizeWildpath(w))
				.ToArray();
			if (includeWildpaths.Length == 0) includeWildpaths = ["*.txt"];
			return (includeWildpaths, excludeWildpaths);
		}


		internal static string NormalizeWildpath(string wilpath) {
			// Remove o caractere '!' para validação, se existir
			var wp = wilpath.StartsWith("!") ? wilpath.Substring(1) : wilpath;
			wp = WildPath.Normalize(wp);
			if (string.IsNullOrWhiteSpace(wp))
				throw new ArgumentException($"Invalid wildcard: '{wilpath}'. Wildcards must not be an empty pattern.");
			if (!WildPath.IsValid(wp))
				throw new ArgumentException($"Invalid wildcard: '{wilpath}'. Wildcards must not contain invalid characters.");
			return wp;
		}
	}
}
