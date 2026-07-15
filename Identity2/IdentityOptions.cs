namespace Identity2
{
    /// <summary>
    /// Configuration data used by Identity service
    /// </summary>
    /// <remarks>
    /// This is based on the .NET Core Options pattern.
    /// </remarks>
    /// <seealso cref="https://docs.microsoft.com/en-us/aspnet/core/fundamentals/configuration/options"/>
    public class IdentityOptions
    {
        /// <summary>
        /// Name of configuration section
        /// </summary>
        public const string Identity = "Identity";

        /// <summary>
        /// Issuer URI
        /// </summary>
        public string IssuerUri { get; set; }

        /// <summary>
        /// Secret for authorizing the API Manager
        /// </summary>
        public string[] ApiManagerSecret { get; set; }

        /// <summary>
        /// Identity service database connection string
        /// </summary>
        public string ConnectionString { get; set; }

        /// <summary>
        /// Account password for hard coded user "alice"
        /// </summary>
        public string PasswordAlice { get; set; }

        /// <summary>
        /// Account password for hard coded user "bob"
        /// </summary>
        public string PasswordBob { get; set; }

        /// <summary>
        /// Account password for hard coded user "hrs"
        /// </summary>
        public string PasswordHurtigrutenSvalbard { get; set; }

        /// <summary>
        /// Account password for hard coded user "booknordics"
        /// </summary>
        public string PasswordBooknordics { get; set; }

        /// <summary>
        /// Account password for hard coded user "pickyourtrail2024"
        /// </summary>
        public string PasswordPickyourtrail2024 { get; set; }

        /// <summary>
        /// Account password for hard coded user "booksl"
        /// </summary>
        public string PasswordBooksl { get; set; }


        public string CommerceUrl { get; set; }


        /// <summary>
        /// Configuration for the admin app
        /// </summary>
        public AdminClientOptions AdminClient { get; set; } = new AdminClientOptions();
    }


    /// <summary>
    /// Configuration data for the admin app
    /// </summary>
    public class AdminClientOptions
    {
        /// <summary>
        /// Admin client origins
        /// </summary>
        public string[] Origin { get; set; } = { };

        /// <summary>
        /// Base path for admin client
        /// </summary>
        public string Base { get; set; } = "";

    }
}
