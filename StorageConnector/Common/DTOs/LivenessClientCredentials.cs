using System.Text.Json.Serialization;

namespace StorageConnector.Common.DTOs
{
	/// <summary>
	/// Short-lived credentials for the client. They only allow streaming video to a liveness session.
	/// </summary>
	public sealed record LivenessClientCredentials
	{
		[JsonPropertyName("accessKeyId")]
		public required string AccessKeyId { get; init; }

		[JsonPropertyName("secretAccessKey")]
		public required string SecretAccessKey { get; init; }

		[JsonPropertyName("sessionToken")]
		public required string SessionToken { get; init; }

		[JsonPropertyName("expiration")]
		public required DateTimeOffset Expiration { get; init; }

		/// <summary>
		/// Leaves the secrets out. A record's generated <c>ToString</c> prints every property, so logging
		/// a <see cref="LivenessSession"/> would otherwise write working credentials to the log.
		/// </summary>
		public override string ToString()
			=> $"{nameof(LivenessClientCredentials)} {{ Expiration = {Expiration:O} }}";
	}
}
