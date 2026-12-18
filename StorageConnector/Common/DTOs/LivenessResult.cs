using System.Text.Json.Serialization;

namespace StorageConnector.Common.DTOs
{
	public enum LivenessStatus
	{
		/// <summary>The client has not started streaming yet.</summary>
		Created,

		/// <summary>The client is streaming, or the provider is still deciding.</summary>
		InProgress,

		/// <summary>The check ran to completion. Not a pass: compare the confidence with a threshold.</summary>
		Succeeded,

		/// <summary>The check could not be completed.</summary>
		Failed,

		/// <summary>The session ran out of time. Create a new one.</summary>
		Expired
	}

	/// <summary>
	/// The server-side verdict of a liveness session.
	/// </summary>
	public sealed record LivenessResult
	{
		[JsonPropertyName("status")]
		public required LivenessStatus Status { get; init; }

		/// <summary>
		/// How sure the provider is that a live person was present, 0-100. Zero unless
		/// <see cref="Status"/> is <see cref="LivenessStatus.Succeeded"/>.
		/// </summary>
		[JsonPropertyName("confidence")]
		public required float Confidence { get; init; }

		/// <summary>
		/// Where the reference image was stored. Set only when <see cref="Status"/> is
		/// <see cref="LivenessStatus.Succeeded"/>, whatever the confidence, so a caller that rejects the
		/// result must still delete the image.
		/// </summary>
		[JsonPropertyName("referenceImage")]
		public CloudFileName? ReferenceImage { get; init; }
	}
}
