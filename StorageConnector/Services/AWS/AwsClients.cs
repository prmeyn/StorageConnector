using Amazon.Rekognition;
using Amazon.S3;
using Amazon.SecurityToken;

namespace StorageConnector.Services.AWS
{
	public sealed class AwsClients
	{
		public required AmazonS3Client AmazonS3Client { get; init; }
		public required AmazonRekognitionClient AmazonRekognitionClient { get; init; }

		/// <summary>Issues the short-lived credentials a client uses for a liveness check.</summary>
		public required AmazonSecurityTokenServiceClient AmazonSecurityTokenServiceClient { get; init; }
	}
}
