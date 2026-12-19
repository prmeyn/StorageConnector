using Amazon.Rekognition.Model;
using StorageConnector.Common.DTOs;

namespace StorageConnector.Services.AWS
{
	/// <summary>
	/// Thresholds for what counts as a usable face, and how close a match must be.
	///
	/// These were hard-coded constants inside the detection method (finding M9). Bound from
	/// <c>StorageConnectors:AWS:FaceQuality</c>; every value is optional and falls back to the previous
	/// hard-coded default, so existing configurations behave exactly as before.
	/// </summary>
	public sealed class FaceQualitySettings
	{
		public float MinSharpness { get; init; } = 50.0f;

		public float MinBrightness { get; init; } = 30.0f;

		/// <summary>Minimum confidence that a detected region really is a face.</summary>
		public float MinConfidence { get; init; } = 80.0f;

		/// <summary>
		/// How similar a face must be to count as the same person, 0-100. Lowering this increases false
		/// matches, which for an identity check means matching the wrong person.
		/// </summary>
		public float MatchThreshold { get; init; } = 98.0f;

		/// <summary>
		/// Applies the thresholds to what Rekognition detected.
		/// </summary>
		internal FaceCheck Check(IEnumerable<FaceDetail> detectedFaces)
		{
			var faces = detectedFaces.Where(face => face.Confidence >= MinConfidence).ToList();

			// Counted as int, not byte: Rekognition can return more than 255 faces and the previous
			// unchecked cast silently wrapped -- 300 faces reported as 44 (finding M5).
			var highQualityFaceCount = faces.Count(face => IsSharp(face) && IsBright(face));

			return new FaceCheck
			{
				FaceCount = highQualityFaceCount,
				Problem = highQualityFaceCount switch
				{
					1 => FaceProblem.None,
					> 1 => FaceProblem.SeveralFaces,
					_ => faces switch
					{
						[] => FaceProblem.NoFace,
						[var face] => IsBright(face) ? FaceProblem.Blurry : FaceProblem.TooDark,
						_ => FaceProblem.SeveralFaces
					}
				}
			};
		}

		private bool IsSharp(FaceDetail face) => face.Quality.Sharpness >= MinSharpness;

		private bool IsBright(FaceDetail face) => face.Quality.Brightness >= MinBrightness;
	}
}
