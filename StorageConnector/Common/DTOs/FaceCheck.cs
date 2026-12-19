using System.Text.Json.Serialization;

namespace StorageConnector.Common.DTOs
{
	/// <summary>Why an image does not show exactly one good-quality face.</summary>
	public enum FaceProblem
	{
		/// <summary>There is exactly one good-quality face.</summary>
		None,

		/// <summary>No face was found.</summary>
		NoFace,

		/// <summary>There is more than one face.</summary>
		SeveralFaces,

		/// <summary>There is one face, but it is too dark. Takes precedence over <see cref="Blurry"/>.</summary>
		TooDark,

		/// <summary>There is one face, but it is not sharp enough.</summary>
		Blurry
	}

	/// <summary>
	/// How many good-quality faces an image shows and, when that is not exactly one, what to tell the
	/// person who took it.
	/// </summary>
	public sealed record FaceCheck
	{
		/// <summary>
		/// The number of good-quality faces, as <see cref="IFaceRecognitionProvider.CountFacesAsync"/>
		/// returns it. A face that is too dark or blurry is not counted.
		/// </summary>
		[JsonPropertyName("faceCount")]
		public required int FaceCount { get; init; }

		/// <summary><see cref="FaceProblem.None"/> exactly when <see cref="FaceCount"/> is one.</summary>
		[JsonPropertyName("problem")]
		public required FaceProblem Problem { get; init; }
	}
}
