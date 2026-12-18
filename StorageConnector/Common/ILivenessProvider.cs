using EarthCountriesInfo;
using StorageConnector.Common.DTOs;

namespace StorageConnector.Common
{
	/// <summary>
	/// Liveness detection: whether a live person was in front of the camera, rather than a photo, a
	/// screen or a replayed video.
	///
	/// The client streams video straight to the cloud provider using the session and the short-lived
	/// credentials from <see cref="CreateLivenessSessionAsync"/>. The verdict is only ever read by the
	/// server, with <see cref="GetLivenessResultAsync"/>: never trust a result reported by the client.
	///
	/// Kept apart from <see cref="IFaceRecognitionProvider"/> because it says nothing about who the
	/// person is, and because a provider can support one without the other.
	/// </summary>
	public interface ILivenessProvider
	{
		/// <summary>
		/// Whether this provider is configured for liveness detection. Only AWS supports it.
		/// </summary>
		bool SupportsLiveness { get; }

		/// <summary>
		/// Creates a liveness session, plus short-lived credentials that can do nothing except stream
		/// video to a liveness session. Stores nothing.
		///
		/// Hand the result to the client straight away: a session that is not used within a few minutes
		/// expires.
		/// </summary>
		/// <param name="regionCountryIsoCode">Selects the configured account, and so the region.</param>
		/// <param name="cancellationToken">Cancels the operation.</param>
		Task<LivenessSession> CreateLivenessSessionAsync(
			CountryIsoCode regionCountryIsoCode,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Reads the verdict of a session. When it succeeded, this also WRITES the session's reference
		/// image to the country's storage account under <paramref name="referenceImageFileName"/>. That
		/// image is personal data and the caller owns its retention. No face template is stored.
		///
		/// <see cref="LivenessStatus.Succeeded"/> only means the check ran to completion. The caller must
		/// also compare <see cref="LivenessResult.Confidence"/> with its own threshold.
		/// </summary>
		/// <param name="regionCountryIsoCode">
		/// Must be the same country used to create the session: sessions exist only in the region of the
		/// account that country maps to.
		/// </param>
		/// <param name="sessionId">The <see cref="LivenessSession.SessionId"/> the server created.</param>
		/// <param name="referenceImageFileName">
		/// The key to store the reference image under, used exactly as given. The image is a JPEG.
		/// </param>
		/// <param name="cancellationToken">Cancels the operation.</param>
		Task<LivenessResult> GetLivenessResultAsync(
			CountryIsoCode regionCountryIsoCode,
			string sessionId,
			CloudFileName referenceImageFileName,
			CancellationToken cancellationToken = default);
	}
}
