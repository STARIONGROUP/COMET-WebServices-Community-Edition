// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PostHandlerLifetimeScopeTestFixture.cs" company="Starion Group S.A.">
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
    using System.Reflection;
    using System.Security.Claims;
    using System.Text;
    using System.Threading.Tasks;

    using Autofac;

    using Carter;
    using Carter.Response;

    using CDP4JsonSerializer;

    using CDP4MessagePackSerializer;

    using CDP4ServicesMessaging.Services.BackgroundMessageProducers;

    using CometServer.Authentication.Bearer;
    using CometServer.Authorization;
    using CometServer.Configuration;
    using CometServer.Health;
    using CometServer.Helpers;
    using CometServer.Modules;
    using CometServer.Services;
    using CometServer.Services.ChangeLog;
    using CometServer.Services.Operations;
    using CometServer.Tasks;

    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Http.Metadata;
    using Microsoft.AspNetCore.Routing;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using Npgsql;

    using NUnit.Framework;

    /// <summary>
    /// Verifies that the POST handlers of the <see cref="SiteDirectoryApi"/> and the <see cref="EngineeringModelApi"/>
    /// resolve their services from the lifetime scope of the POST and dispose it when authorization fails. The paths
    /// after a successful authorization need a database and are covered by the integration tests
    /// </summary>
    [TestFixture]
    public class PostHandlerLifetimeScopeTestFixture
    {
        private const string SiteDirectoryPath = "/SiteDirectory/f13de6f8-b03a-46e7-a492-53b2f260f294";

        private const string IterationPath = "/EngineeringModel/9ec982e4-ef72-4953-aa85-b158a95d8d56/iteration/e163c5ad-f32b-4387-b805-f4b34600bc2c";

        private const string IdentifierClaimName = "sub";

        private IContainer container;

        private Mock<ICdp4TransactionManager> transactionManager;

        private Mock<IAsyncDisposable> transactionManagerDisposal;

        private Mock<IAppConfigService> appConfigService;

        private Mock<IDataSource> dataSource;

        private Mock<ICometHasStartedService> cometHasStartedService;

        [SetUp]
        public void SetUp()
        {
            this.transactionManager = new Mock<ICdp4TransactionManager>();

            // the transaction manager holds the database connection of the POST: its disposal shows that the scope was disposed
            this.transactionManagerDisposal = this.transactionManager.As<IAsyncDisposable>();
            this.transactionManagerDisposal.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);

            var builder = new ContainerBuilder();
            builder.RegisterType<RequestUtils>().As<IRequestUtils>().InstancePerLifetimeScope();
            builder.Register(_ => this.transactionManager.Object).As<ICdp4TransactionManager>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<ICredentialsService>().Object).As<ICredentialsService>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<ICdp4JsonSerializer>().Object).As<ICdp4JsonSerializer>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<IHeaderInfoProvider>().Object).As<IHeaderInfoProvider>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<CometServer.Services.IServiceProvider>().Object).As<CometServer.Services.IServiceProvider>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<IMetaInfoProvider>().Object).As<IMetaInfoProvider>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<IOperationProcessor>().Object).As<IOperationProcessor>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<IFileBinaryService>().Object).As<IFileBinaryService>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<IRevisionService>().Object).As<IRevisionService>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<IMessagePackSerializer>().Object).As<IMessagePackSerializer>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<IPermissionInstanceFilterService>().Object).As<IPermissionInstanceFilterService>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<IChangeLogService>().Object).As<IChangeLogService>().InstancePerLifetimeScope();
            builder.Register(_ => new Mock<IModelCreatorManager>().Object).As<IModelCreatorManager>().InstancePerLifetimeScope();
            this.container = builder.Build();

            var appConfig = new AppConfig
            {
                AuthenticationConfig = new AuthenticationConfig
                {
                    ExternalJwtAuthenticationConfig = new ExternalJwtAuthenticationConfig { IdentifierClaimName = IdentifierClaimName }
                }
            };

            this.appConfigService = new Mock<IAppConfigService>();
            this.appConfigService.Setup(x => x.AppConfig).Returns(appConfig);

            this.dataSource = new Mock<IDataSource>();

            this.cometHasStartedService = new Mock<ICometHasStartedService>();
            this.cometHasStartedService.Setup(x => x.GetHasStartedAndIsReady()).Returns(new ServerStatus(true, DateTime.Now));
        }

        [TearDown]
        public void TearDown()
        {
            this.container.Dispose();
        }

        [TestCase(SiteDirectoryPath)]
        [TestCase(IterationPath)]
        public async Task VerifyThatAPostThatIsNotAuthorizedDisposesItsScope(string path)
        {
            // an external JWT without the identifier claim is not authorized, before the database is used
            var httpContext = CreateHttpContext(path, new ClaimsIdentity([], JwtBearerDefaults.ExternalAuthenticationScheme));
            httpContext.Request.Headers.Authorization = $"{JwtBearerDefaults.ExternalAuthenticationScheme} token";

            await this.PostAsync(path, httpContext);

            // UpdateWithNotAutherizedSettings answers an authenticated user that is not authorized with 403
            Assert.That(httpContext.Response.StatusCode, Is.EqualTo((int)HttpStatusCode.Forbidden));
            this.transactionManagerDisposal.Verify(x => x.DisposeAsync(), Times.Once);
            this.dataSource.Verify(x => x.OpenNewConnectionAsync(), Times.Never);
        }

        [TestCase(SiteDirectoryPath)]
        [TestCase(IterationPath)]
        public void VerifyThatAPostWhoseAuthorizationFailsOnTheDatabaseDisposesItsScope(string path)
        {
            this.dataSource.Setup(x => x.OpenNewConnectionAsync()).ThrowsAsync(new NpgsqlException("the database is down"));

            var httpContext = CreateHttpContext(path, new ClaimsIdentity([new Claim(ClaimTypes.Name, "admin")], "Basic"));

            Assert.That(async () => await this.PostAsync(path, httpContext), Throws.TypeOf<NpgsqlException>());
            this.transactionManagerDisposal.Verify(x => x.DisposeAsync(), Times.Once);
        }

        [Test]
        public void VerifyThatThePostRoutesTakeNoServicesFromTheRequest()
        {
            // a service that minimal APIs inject into a handler comes from the request scope, which is disposed when the
            // request ends, and it is not the instance that the other services of the POST share
            var builder = WebApplication.CreateBuilder();

            // the GET handlers take services, which minimal APIs only bind when they are registered services: register
            // every interface that a method of the APIs takes, including the compiler-generated route handler lambdas
            var serviceTypes = new[] { typeof(SiteDirectoryApi), typeof(EngineeringModelApi) }
                .SelectMany(x => x.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .SelectMany(x => x.GetParameters())
                .Select(x => x.ParameterType)
                .Where(x => x.IsInterface)
                .Distinct();

            foreach (var serviceType in serviceTypes)
            {
                builder.Services.AddScoped(serviceType, _ => throw new InvalidOperationException("the route is only built, not called"));
            }

            var application = builder.Build();

            new TestSiteDirectoryApi(this.appConfigService.Object, this.cometHasStartedService.Object, this.dataSource.Object, this.container).AddRoutes(application);
            new TestEngineeringModelApi(this.appConfigService.Object, this.cometHasStartedService.Object, this.dataSource.Object, this.container).AddRoutes(application);

            var postEndpoints = ((IEndpointRouteBuilder)application).DataSources
                .SelectMany(x => x.Endpoints)
                .OfType<RouteEndpoint>()
                .Where(x => x.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains("POST") == true)
                .ToList();

            Assert.That(postEndpoints.Select(x => x.RoutePattern.RawText),
                Is.EquivalentTo(new[] { "SiteDirectory/{iid:guid}", "EngineeringModel/{engineeringModelIid:guid}/iteration/{iterationIid:guid}" }));

            foreach (var endpoint in postEndpoints)
            {
                var handler = endpoint.Metadata.GetMetadata<MethodInfo>();

                Assert.That(handler, Is.Not.Null, endpoint.DisplayName);
                Assert.That(handler.GetParameters().Select(x => x.ParameterType), Is.EqualTo(new[] { typeof(HttpRequest), typeof(HttpResponse) }), endpoint.DisplayName);
            }
        }

        private Task PostAsync(string path, HttpContext httpContext)
        {
            if (path == SiteDirectoryPath)
            {
                var siteDirectoryApi = new TestSiteDirectoryApi(this.appConfigService.Object, this.cometHasStartedService.Object, this.dataSource.Object, this.container);
                return siteDirectoryApi.CallPostSiteDirectoryAsync(httpContext.Request, httpContext.Response);
            }

            var engineeringModelApi = new TestEngineeringModelApi(this.appConfigService.Object, this.cometHasStartedService.Object, this.dataSource.Object, this.container);
            return engineeringModelApi.CallPostIterationAsync(httpContext.Request, httpContext.Response);
        }

        private static DefaultHttpContext CreateHttpContext(string path, ClaimsIdentity identity)
        {
            var httpContext = new DefaultHttpContext
            {
                // Carter writes JSON through a response negotiator
                RequestServices = new ServiceCollection().AddOptions().AddSingleton<IResponseNegotiator, DefaultJsonResponseNegotiator>().BuildServiceProvider(),
                User = new ClaimsPrincipal(identity),
                Response = { Body = new MemoryStream() }
            };

            httpContext.Request.Method = "POST";
            httpContext.Request.Path = path;
            httpContext.Request.ContentType = "application/json";
            httpContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("{}"));

            return httpContext;
        }

        /// <summary>
        /// Exposes the POST handler of the <see cref="SiteDirectoryApi"/>
        /// </summary>
        private sealed class TestSiteDirectoryApi(IAppConfigService appConfigService, ICometHasStartedService cometHasStartedService, IDataSource dataSource, ILifetimeScope lifetimeScope)
            : SiteDirectoryApi(appConfigService, cometHasStartedService, new Mock<ITokenGeneratorService>().Object,
                NullLoggerFactory.Instance, new Mock<IBackgroundThingsMessageProducer>().Object, new Mock<ICometTaskService>().Object, dataSource, lifetimeScope)
        {
            public Task CallPostSiteDirectoryAsync(HttpRequest req, HttpResponse res)
            {
                return this.PostSiteDirectoryAsync(req, res);
            }
        }

        /// <summary>
        /// Exposes the POST handler of the <see cref="EngineeringModelApi"/>
        /// </summary>
        private sealed class TestEngineeringModelApi(IAppConfigService appConfigService, ICometHasStartedService cometHasStartedService, IDataSource dataSource, ILifetimeScope lifetimeScope)
            : EngineeringModelApi(appConfigService, cometHasStartedService, new Mock<ITokenGeneratorService>().Object,
                NullLoggerFactory.Instance, new Mock<IBackgroundThingsMessageProducer>().Object, new Mock<ICometTaskService>().Object, dataSource, lifetimeScope)
        {
            public Task CallPostIterationAsync(HttpRequest req, HttpResponse res)
            {
                return this.PostIterationAsync(req, res);
            }
        }
    }
}
