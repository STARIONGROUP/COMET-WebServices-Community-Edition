// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CometTasksModuleTestFixture.cs" company="Starion Group S.A.">
//    Copyright (c) 2015-2026 Starion Group S.A.
//
//    Author: Sam Gerené, Alex Vorobiev, Alexander van Delft, Nathanael Smiechowski, Antoine Théate
//
//    This file is part of CDP4-COMET Webservices Community Edition.
//    The CDP4-COMET Webservices Community Edition is the STARION implementation of ECSS-E-TM-10-25 Annex A and Annex C.
//
//    The CDP4-COMET Webservices Community Edition is free software; you can redistribute it and/or
//    modify it under the terms of the GNU Affero General Public
//    License as published by the Free Software Foundation; either
//    version 3 of the License, or (at your option) any later version.
//
//    The CDP4-COMET Webservices Community Edition is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
//    GNU Affero General Public License for more details.
//
//    You should have received a copy of the GNU Affero General Public License
//    along with this program.  If not, see <http://www.gnu.org/licenses/>.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------


namespace CometServer.Tests.Modules
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Security.Claims;
    using System.Threading.Tasks;

    using Carter;
    using Carter.Response;

    using CDP4ServicesMessaging.Services.BackgroundMessageProducers;

    using CometServer.Authentication.Bearer;
    using CometServer.Authorization;
    using CometServer.Configuration;
    using CometServer.Health;
    using CometServer.Helpers;
    using CometServer.Modules;
    using CometServer.Modules.Tasks;
    using CometServer.Services;
    using CometServer.Tasks;

    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Routing;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using NUnit.Framework;

    /// <summary>
    /// Test fixture for the <see cref="CometTasksModule"/> routes
    /// </summary>
    [TestFixture]
    public class CometTasksModuleTestFixture
    {
        private const string IdentifierClaimName = "sub";

        private Mock<IDataSource> dataSource;

        private Mock<ICometTaskService> cometTaskService;

        private Mock<ICredentialsService> credentialsService;

        [SetUp]
        public void SetUp()
        {
            this.dataSource = new Mock<IDataSource>();
            this.cometTaskService = new Mock<ICometTaskService>();
            this.credentialsService = new Mock<ICredentialsService>();
        }

        [Test]
        public async Task VerifyThatTheTasksOfAnExternalJwtAreAuthorizedByItsIdentifierClaim()
        {
            // a POST resolves the person of an external JWT from its identifier claim, not from the name of the identity.
            // The tasks have to be queried for that same person: a JWT without the claim is not authorized, before the
            // database is used
            var module = this.CreateModule();

            var queryTasksContext = CreateExternalJwtHttpContext();
            await module.QueryTasks(queryTasksContext.Request, queryTasksContext.Response, this.credentialsService.Object);

            var queryTaskContext = CreateExternalJwtHttpContext();
            await module.QueryTask(queryTaskContext.Request, queryTaskContext.Response, this.credentialsService.Object, Guid.NewGuid());

            Assert.Multiple(() =>
            {
                // UpdateWithNotAutherizedSettings answers an authenticated user that is not authorized with 403
                Assert.That(queryTasksContext.Response.StatusCode, Is.EqualTo((int)HttpStatusCode.Forbidden));
                Assert.That(queryTaskContext.Response.StatusCode, Is.EqualTo((int)HttpStatusCode.Forbidden));
            });

            this.dataSource.Verify(x => x.OpenNewConnectionAsync(), Times.Never);
            this.credentialsService.Verify(x => x.ResolveCredentialsAsync(It.IsAny<Npgsql.NpgsqlTransaction>(), It.IsAny<string>()), Times.Never);
            this.cometTaskService.Verify(x => x.QueryTasks(It.IsAny<Guid>()), Times.Never);
            this.cometTaskService.Verify(x => x.QueryTask(It.IsAny<Guid>()), Times.Never);
        }

        [Test]
        public async Task VerifyThatAServerThatIsNotReadyAnswersATaskRouteOnce()
        {
            var cometHasStartedService = new Mock<ICometHasStartedService>();
            cometHasStartedService.Setup(x => x.GetHasStartedAndIsReady()).Returns(new ServerStatus(false, DateTime.Now));

            var module = this.CreateModule(cometHasStartedService.Object);

            var httpContext = CreateExternalJwtHttpContext();
            await module.QueryTasks(httpContext.Request, httpContext.Response, this.credentialsService.Object);

            httpContext.Response.Body.Position = 0;
            var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();

            Assert.Multiple(() =>
            {
                Assert.That(httpContext.Response.StatusCode, Is.EqualTo((int)HttpStatusCode.ServiceUnavailable));
                Assert.That(body, Is.EqualTo("\"not yet started and not yet ready to accept requests\""), "the response is one JSON document");
            });
        }

        [Test]
        public void VerifyThatEveryTaskRouteRequiresAuthorization()
        {
            // without authorization metadata the authentication handlers do not run, and every request is answered
            // with 401 "not authenticated", so a client can never poll its task
            var builder = WebApplication.CreateBuilder();

            // the route handlers take an ICredentialsService, which minimal APIs only bind when it is a registered service
            builder.Services.AddScoped(_ => new Mock<ICredentialsService>().Object);

            var application = builder.Build();

            var module = this.CreateModule();
            module.AddRoutes(application);

            var endpoints = ((IEndpointRouteBuilder)application).DataSources.SelectMany(x => x.Endpoints).OfType<RouteEndpoint>().ToList();

            Assert.That(endpoints.Select(x => x.RoutePattern.RawText), Is.EquivalentTo(new[] { "/tasks", "/tasks/{taskId:guid}", "/tasks/{taskId:guid}" }));

            foreach (var endpoint in endpoints)
            {
                var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(x => x.Policy).ToArray();

                Assert.That(policies, Is.EquivalentTo(ApiBase.AuthenticationSchemes), endpoint.DisplayName);
            }
        }

        private CometTasksModule CreateModule(ICometHasStartedService cometHasStartedService = null)
        {
            if (cometHasStartedService == null)
            {
                var ready = new Mock<ICometHasStartedService>();
                ready.Setup(x => x.GetHasStartedAndIsReady()).Returns(new ServerStatus(true, DateTime.Now));
                cometHasStartedService = ready.Object;
            }

            var appConfig = new AppConfig
            {
                AuthenticationConfig = new AuthenticationConfig
                {
                    ExternalJwtAuthenticationConfig = new ExternalJwtAuthenticationConfig { IdentifierClaimName = IdentifierClaimName }
                }
            };

            var appConfigService = new Mock<IAppConfigService>();
            appConfigService.Setup(x => x.AppConfig).Returns(appConfig);

            return new CometTasksModule(appConfigService.Object, cometHasStartedService, new Mock<ITokenGeneratorService>().Object, NullLoggerFactory.Instance,
                new Mock<IBackgroundThingsMessageProducer>().Object, this.cometTaskService.Object, this.dataSource.Object);
        }

        /// <summary>
        /// Creates the <see cref="HttpContext"/> of a request with an external JWT that has a name, but not the
        /// identifier claim
        /// </summary>
        private static DefaultHttpContext CreateExternalJwtHttpContext()
        {
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "admin")], JwtBearerDefaults.ExternalAuthenticationScheme);

            var httpContext = new DefaultHttpContext
            {
                // Carter writes JSON through a response negotiator
                RequestServices = new ServiceCollection().AddOptions().AddSingleton<IResponseNegotiator, DefaultJsonResponseNegotiator>().BuildServiceProvider(),
                User = new ClaimsPrincipal(identity),
                Response = { Body = new MemoryStream() }
            };

            httpContext.Request.Headers.Authorization = $"{JwtBearerDefaults.ExternalAuthenticationScheme} token";

            return httpContext;
        }
    }
}
