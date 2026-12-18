using System.Text.Json.Serialization;

namespace StorageConnector.Common.DTOs
{
	/// <summary>
	/// Everything a client needs to run one liveness check.
	/// </summary>
	public sealed record LivenessSession
	{
		/// <summary>
		/// The provider's session identifier. Keep it on the server as well: it is what
		/// <see cref="ILivenessProvider.GetLivenessResultAsync"/> takes.
		/// </summary>
		[JsonPropertyName("sessionId")]
		public required string SessionId { get; init; }

		/// <summary>The region the client must stream to, for example <c>eu-west-1</c>.</summary>
		[JsonPropertyName("region")]
		public required string Region { get; init; }

		[JsonPropertyName("credentials")]
		public required LivenessClientCredentials Credentials { get; init; }
	}
}
