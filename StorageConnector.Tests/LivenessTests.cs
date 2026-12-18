using System.Text;
using Amazon;
using Amazon.Rekognition;
using Amazon.Rekognition.Model;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SecurityToken;
using EarthCountriesInfo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using StorageConnector.Common;
using StorageConnector.Common.DTOs;
using StorageConnector.Services.AWS;
using StorageConnector.Services.Azure;
using StorageConnector.Services.GCP;
using StsModel = Amazon.SecurityToken.Model;

namespace StorageConnector.Tests;

/// <summary>
/// Tests for liveness detection. The AWS clients are replaced by fakes, so nothing here needs
/// credentials or a network.
/// </summary>
public class LivenessTests
{
	private const string Aws = """
	{
	  "StorageConnectors": {
	    "AWS": {
	      "AwsCredentials": { "AccessKey": "AKIAEXAMPLE", "SecretAccessKey": "secret" },
	      "CountryIsoCodeMapToAccountName": { "DK": "danish-bucket", "IN": "indian-bucket" },
	      "Accounts": [
	        { "BucketName": "indian-bucket", "AwsRegion": "ap-south-1" },
	        { "BucketName": "danish-bucket", "AwsRegion": "eu-north-1", "AwsRegionRekognition": "eu-west-1" }
	      ]
	    }
	  }
	}
	""";

	private const string Azure = """
	{
	  "StorageConnectors": {
	    "Azure": {
	      "Accounts": [ { "AccountName": "mystorageaccount", "AccountKey": "a2V5", "ContainerName": "uploads" } ],
	      "VisionAccount": { "Endpoint": "https://example.cognitiveservices.azure.com/", "ApiKey": "not-a-real-key" }
	    }
	  }
	}
	""";

	private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0];

	private static IConfiguration Config(string json) =>
		new ConfigurationBuilder().AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(json))).Build();

	private static StorageConnectorService Facade(string json) => new(
		new AzureBlobStorageService(new AzureBlobStoragesInitializer(Config(json)), NullLogger<AzureBlobStorageService>.Instance),
		new AmazonS3BucketService(new AmazonS3BucketsInitializer(Config(json)), NullLogger<AmazonS3BucketService>.Instance),
		new GCPStorageService(new GCPStoragesInitializer(Config(json)), NullLogger<GCPStorageService>.Instance),
		NullLogger<StorageConnectorService>.Instance);

	/// <summary>An AWS service whose Danish account is served by fakes.</summary>
	private sealed class FakeAws
	{
		public FakeS3 S3 { get; } = new();
		public FakeRekognition Rekognition { get; } = new();
		public FakeSts Sts { get; } = new();
		public AmazonS3BucketService Service { get; }

		public FakeAws()
		{
			var initializer = new AmazonS3BucketsInitializer(Config(Aws));
			initializer.AccountNamesMappedToAmazonS3Client["danish-bucket"] = new AwsClients
			{
				AmazonS3Client = S3,
				AmazonRekognitionClient = Rekognition,
				AmazonSecurityTokenServiceClient = Sts
			};
			Service = new AmazonS3BucketService(initializer, NullLogger<AmazonS3BucketService>.Instance);
		}
	}

	private sealed class FakeS3() : AmazonS3Client(new AnonymousAWSCredentials(), RegionEndpoint.EUNorth1)
	{
		public List<(string Bucket, string Key, string ContentType, byte[] Body)> Puts { get; } = [];

		public override async Task<PutObjectResponse> PutObjectAsync(PutObjectRequest request, CancellationToken cancellationToken = default)
		{
			using var body = new MemoryStream();
			await request.InputStream.CopyToAsync(body, cancellationToken);
			Puts.Add((request.BucketName, request.Key, request.ContentType, body.ToArray()));
			return new PutObjectResponse();
		}
	}

	private sealed class FakeRekognition() : AmazonRekognitionClient(new AnonymousAWSCredentials(), RegionEndpoint.EUWest1)
	{
		public GetFaceLivenessSessionResultsResponse Results { get; set; } = new();
		public string? RequestedSessionId { get; private set; }

		public override Task<CreateFaceLivenessSessionResponse> CreateFaceLivenessSessionAsync(
			CreateFaceLivenessSessionRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult(new CreateFaceLivenessSessionResponse { SessionId = "0a1b2c3d-0000-4000-8000-000000000001" });

		public override Task<GetFaceLivenessSessionResultsResponse> GetFaceLivenessSessionResultsAsync(
			GetFaceLivenessSessionResultsRequest request, CancellationToken cancellationToken = default)
		{
			RequestedSessionId = request.SessionId;
			return Task.FromResult(Results);
		}
	}

	private sealed class FakeSts() : AmazonSecurityTokenServiceClient(new AnonymousAWSCredentials(), RegionEndpoint.EUWest1)
	{
		public StsModel.GetFederationTokenRequest? Request { get; private set; }

		public override Task<StsModel.GetFederationTokenResponse> GetFederationTokenAsync(
			StsModel.GetFederationTokenRequest request, CancellationToken cancellationToken = default)
		{
			Request = request;
			return Task.FromResult(new StsModel.GetFederationTokenResponse
			{
				Credentials = new StsModel.Credentials
				{
					AccessKeyId = "ASIATEMPORARY0000000",
					SecretAccessKey = "temporary-secret",
					SessionToken = "temporary-token",
					Expiration = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc)
				}
			});
		}
	}

	// ------------------------------------------------------ Provider support

	[Fact]
	public void SupportsLiveness_IsTrueForAwsOnly()
	{
		Assert.True(Facade(Aws).SupportsLiveness);
		Assert.False(Facade(Azure).SupportsLiveness);
		Assert.False(Facade("{}").SupportsLiveness);

		Assert.False(typeof(AzureBlobStorageService).IsAssignableTo(typeof(ILivenessProvider)));
		Assert.False(typeof(GCPStorageService).IsAssignableTo(typeof(ILivenessProvider)));
	}

	/// <summary>Never an empty or failed result, which a caller could mistake for a real verdict.</summary>
	[Fact]
	public async Task UnsupportedProvider_ThrowsNotSupported()
	{
		var service = Facade(Azure);

		await Assert.ThrowsAsync<NotSupportedException>(() =>
			service.CreateLivenessSessionAsync(CountryIsoCode.DK, TestContext.Current.CancellationToken));
		await Assert.ThrowsAsync<NotSupportedException>(() =>
			service.GetLivenessResultAsync(CountryIsoCode.DK, "0a1b2c3d-0000-4000-8000-000000000001", new CloudFileName("selfie.jpg"), TestContext.Current.CancellationToken));
	}

	/// <summary>Sessions and the credentials for them must come from the Rekognition region, not the bucket's.</summary>
	[Fact]
	public void StsClient_UsesTheRekognitionRegion()
	{
		var clients = new AmazonS3BucketsInitializer(Config(Aws)).AccountNamesMappedToAmazonS3Client;

		Assert.Equal("eu-west-1", clients["danish-bucket"].AmazonSecurityTokenServiceClient.Config.RegionEndpoint.SystemName);
		Assert.Equal("ap-south-1", clients["indian-bucket"].AmazonSecurityTokenServiceClient.Config.RegionEndpoint.SystemName);
	}

	// ----------------------------------------------------- Creating a session

	[Fact]
	public async Task CreateSession_ReturnsTheSessionRegionAndTemporaryCredentials()
	{
		var session = await new FakeAws().Service.CreateLivenessSessionAsync(CountryIsoCode.DK, TestContext.Current.CancellationToken);

		Assert.Equal("0a1b2c3d-0000-4000-8000-000000000001", session.SessionId);
		Assert.Equal("eu-west-1", session.Region);
		Assert.Equal("ASIATEMPORARY0000000", session.Credentials.AccessKeyId);
		Assert.Equal("temporary-secret", session.Credentials.SecretAccessKey);
		Assert.Equal("temporary-token", session.Credentials.SessionToken);
		Assert.Equal(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero), session.Credentials.Expiration);
	}

	/// <summary>
	/// These credentials go to a phone. Widening the policy would hand every user the server's AWS
	/// permissions, so the whole document is pinned.
	/// </summary>
	[Fact]
	public async Task ClientCredentials_CanOnlyStartALivenessSession_AndAreShortLived()
	{
		var aws = new FakeAws();
		await aws.Service.CreateLivenessSessionAsync(CountryIsoCode.DK, TestContext.Current.CancellationToken);

		Assert.Equal(
			"""{"Version":"2012-10-17","Statement":[{"Effect":"Allow","Action":"rekognition:StartFaceLivenessSession","Resource":"*"}]}""",
			aws.Sts.Request!.Policy);
		Assert.Equal(900, aws.Sts.Request.DurationSeconds);
		Assert.InRange(aws.Sts.Request.Name.Length, 2, 32);
	}

	[Fact]
	public async Task PrintingASession_DoesNotRevealTheCredentials()
	{
		var session = await new FakeAws().Service.CreateLivenessSessionAsync(CountryIsoCode.DK, TestContext.Current.CancellationToken);
		var printed = session.ToString();

		Assert.Contains("0a1b2c3d-0000-4000-8000-000000000001", printed);
		Assert.DoesNotContain("ASIATEMPORARY0000000", printed);
		Assert.DoesNotContain("temporary-secret", printed);
		Assert.DoesNotContain("temporary-token", printed);
	}

	// ----------------------------------------------------- Reading the result

	[Fact]
	public async Task SucceededSession_StoresTheReferenceImage_InTheCountrysBucket()
	{
		var aws = new FakeAws();
		aws.Rekognition.Results = new GetFaceLivenessSessionResultsResponse
		{
			Status = LivenessSessionStatus.SUCCEEDED,
			Confidence = 99.6f,
			ReferenceImage = new AuditImage { Bytes = new MemoryStream(Jpeg) }
		};

		var result = await aws.Service.GetLivenessResultAsync(
			CountryIsoCode.DK, "0a1b2c3d-0000-4000-8000-000000000001", new CloudFileName("dk/selfie.jpg"), TestContext.Current.CancellationToken);

		Assert.Equal("0a1b2c3d-0000-4000-8000-000000000001", aws.Rekognition.RequestedSessionId);
		Assert.Equal(LivenessStatus.Succeeded, result.Status);
		Assert.Equal(99.6f, result.Confidence);
		Assert.Equal("dk/selfie.jpg", result.ReferenceImage!.Value.Value);

		var put = Assert.Single(aws.S3.Puts);
		Assert.Equal(("danish-bucket", "dk/selfie.jpg", "image/jpeg"), (put.Bucket, put.Key, put.ContentType));
		Assert.Equal(Jpeg, put.Body);
	}

	/// <summary>An unsuccessful session must store nothing and never carry a confidence that looks like a pass.</summary>
	[Theory]
	[InlineData("CREATED", LivenessStatus.Created)]
	[InlineData("IN_PROGRESS", LivenessStatus.InProgress)]
	[InlineData("FAILED", LivenessStatus.Failed)]
	[InlineData("EXPIRED", LivenessStatus.Expired)]
	public async Task UnsuccessfulSession_StoresNothing(string awsStatus, LivenessStatus expected)
	{
		var aws = new FakeAws();
		aws.Rekognition.Results = new GetFaceLivenessSessionResultsResponse
		{
			Status = awsStatus,
			Confidence = 99f,
			ReferenceImage = new AuditImage { Bytes = new MemoryStream(Jpeg) }
		};

		var result = await aws.Service.GetLivenessResultAsync(
			CountryIsoCode.DK, "0a1b2c3d-0000-4000-8000-000000000001", new CloudFileName("selfie.jpg"), TestContext.Current.CancellationToken);

		Assert.Equal(expected, result.Status);
		Assert.Equal(0, result.Confidence);
		Assert.Null(result.ReferenceImage);
		Assert.Empty(aws.S3.Puts);
	}

	[Theory]
	[InlineData("SOMETHING_NEW")]
	[InlineData(null)]
	public async Task UnknownStatus_IsNeverAPass(string? awsStatus)
	{
		var aws = new FakeAws();
		aws.Rekognition.Results = new GetFaceLivenessSessionResultsResponse
		{
			Status = awsStatus is null ? null : new LivenessSessionStatus(awsStatus)
		};

		await Assert.ThrowsAsync<InvalidOperationException>(() => aws.Service.GetLivenessResultAsync(
			CountryIsoCode.DK, "0a1b2c3d-0000-4000-8000-000000000001", new CloudFileName("selfie.jpg"), TestContext.Current.CancellationToken));
		Assert.Empty(aws.S3.Puts);
	}

	[Fact]
	public async Task SucceededSession_WithoutAReferenceImage_Throws()
	{
		var aws = new FakeAws();
		aws.Rekognition.Results = new GetFaceLivenessSessionResultsResponse { Status = LivenessSessionStatus.SUCCEEDED, Confidence = 99f };

		await Assert.ThrowsAsync<InvalidOperationException>(() => aws.Service.GetLivenessResultAsync(
			CountryIsoCode.DK, "0a1b2c3d-0000-4000-8000-000000000001", new CloudFileName("selfie.jpg"), TestContext.Current.CancellationToken));
	}

	[Theory]
	[InlineData("")]
	[InlineData("  ")]
	public async Task GetResult_RequiresASessionId(string sessionId)
	{
		await Assert.ThrowsAsync<ArgumentException>(() => new FakeAws().Service.GetLivenessResultAsync(
			CountryIsoCode.DK, sessionId, new CloudFileName("selfie.jpg"), TestContext.Current.CancellationToken));
	}
}
