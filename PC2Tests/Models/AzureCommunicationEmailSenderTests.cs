using Azure;
using Azure.Communication.Email;
using IdentityLogin.Models;
using Microsoft.Extensions.Configuration;
using Moq;

namespace PC2.Models.Tests;

[TestClass]
public class AzureCommunicationEmailSenderTests
{
    private const string SenderAddress = "DoNotReply@example.org";

    private Mock<EmailClient> _clientMock = null!;
    private EmailMessage? _sentMessage;

    [TestInitialize]
    public void Setup()
    {
        _clientMock = new Mock<EmailClient>();
        SetupSendStatus(EmailSendStatus.Succeeded);
    }

    private void SetupSendStatus(EmailSendStatus status)
    {
        var operation = new Mock<EmailSendOperation>();
        operation.Setup(o => o.Id).Returns("operation-id");
        operation.Setup(o => o.Value).Returns(EmailModelFactory.EmailSendResult("operation-id", status));

        _clientMock
            .Setup(c => c.SendAsync(WaitUntil.Completed, It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .Callback<WaitUntil, EmailMessage, CancellationToken>((_, message, _) => _sentMessage = message)
            .ReturnsAsync(operation.Object);
    }

    private AzureCommunicationEmailSender CreateSender(string? senderAddress = SenderAddress) =>
        new(() => _clientMock.Object, senderAddress);

    [TestMethod]
    public async Task SendHtmlEmailAsync_SendsFromNoReplyAddressToRecipient()
    {
        await CreateSender().SendHtmlEmailAsync("info@example.org", "Subject", "Plain text", "<p>Html</p>");

        Assert.IsNotNull(_sentMessage);
        Assert.AreEqual(SenderAddress, _sentMessage.SenderAddress);
        Assert.AreEqual("info@example.org", _sentMessage.Recipients.To.Single().Address);
        Assert.AreEqual("Subject", _sentMessage.Content.Subject);
        Assert.AreEqual("Plain text", _sentMessage.Content.PlainText);
        Assert.AreEqual("<p>Html</p>", _sentMessage.Content.Html);
    }

    [TestMethod]
    public async Task SendHtmlEmailAsync_NotSucceeded_Throws()
    {
        SetupSendStatus(EmailSendStatus.Failed);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateSender().SendHtmlEmailAsync("info@example.org", "Subject", "Plain text", "<p>Html</p>"));
    }

    [TestMethod]
    public async Task SendHtmlEmailAsync_NoSenderAddress_ThrowsWithoutSending()
    {
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateSender(senderAddress: "").SendHtmlEmailAsync("info@example.org", "Subject", "Plain text", "<p>Html</p>"));

        _clientMock.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task SendHtmlEmailAsync_NoEndpointConfigured_Throws()
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["PC2NoReplyEmail"] = SenderAddress })
            .Build();

        // The sender is created even without an endpoint, so pages that use it still load
        var sender = new AzureCommunicationEmailSender(config);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            sender.SendHtmlEmailAsync("info@example.org", "Subject", "Plain text", "<p>Html</p>"));
    }
}
