using Azure;
using Azure.Communication.Email;
using Azure.Identity;

namespace IdentityLogin.Models
{
    public interface IEmailSender
    {
        /// <summary>
        /// Sends an HTML email from the PC2 noreply address. Throws if the email could not be sent.
        /// </summary>
        /// <param name="toEmail">The recipient's email address</param>
        /// <param name="subject">The subject of the email</param>
        /// <param name="plainTextContent">The plain text version of the email for clients that don't display HTML</param>
        /// <param name="htmlContent">The HTML version of the email</param>
        Task SendHtmlEmailAsync(string toEmail, string subject, string plainTextContent, string htmlContent);
    }

    /// <summary>
    /// Sends email through Azure Communication Services, signing in with the app's managed identity
    /// (or your Azure CLI / Visual Studio sign-in when run locally).
    /// </summary>
    public class AzureCommunicationEmailSender : IEmailSender
    {
        public const string EndpointKey = "AzureCommunicationServices:Endpoint";

        private readonly Lazy<EmailClient> _client;
        private readonly string? _senderAddress;

        public AzureCommunicationEmailSender(IConfiguration config)
            : this(() => CreateClient(config[EndpointKey]), config.GetSection("PC2NoReplyEmail").Value)
        {
        }

        /// <param name="createClient">Creates the client the first time an email is sent</param>
        /// <param name="senderAddress">The noreply address. It must be a sender address on a domain connected to the
        /// Communication Services resource.</param>
        public AzureCommunicationEmailSender(Func<EmailClient> createClient, string? senderAddress)
        {
            // Created on first use, so a missing setting fails the send (which is logged) instead of the page or app startup
            _client = new Lazy<EmailClient>(createClient);
            _senderAddress = senderAddress;
        }

        public async Task SendHtmlEmailAsync(string toEmail, string subject, string plainTextContent, string htmlContent)
        {
            if (string.IsNullOrWhiteSpace(_senderAddress))
            {
                throw new InvalidOperationException("PC2NoReplyEmail is not configured.");
            }

            EmailMessage message = new(
                senderAddress: _senderAddress,
                recipientAddress: toEmail,
                content: new EmailContent(subject) { PlainText = plainTextContent, Html = htmlContent });

            // Waits until Azure has accepted or rejected the email, so a failed send is reported to the caller
            EmailSendOperation operation = await _client.Value.SendAsync(WaitUntil.Completed, message);
            if (operation.Value.Status != EmailSendStatus.Succeeded)
            {
                throw new InvalidOperationException($"Email {operation.Id} was not sent. Status: {operation.Value.Status}");
            }
        }

        private static EmailClient CreateClient(string? endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                throw new InvalidOperationException($"{EndpointKey} is not configured.");
            }

            return new EmailClient(new Uri(endpoint), new DefaultAzureCredential());
        }
    }
}
