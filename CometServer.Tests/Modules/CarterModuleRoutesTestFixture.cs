// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CarterModuleRoutesTestFixture.cs" company="Starion Group S.A.">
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
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;

    using Carter;

    using CometServer.Configuration;

    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Routing;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using NUnit.Framework;

    /// <summary>
    /// Verifies which Carter modules the CometServer has, and which routes they add with which authorization. The
    /// routes are the interface of the server: a change of this list is a change of that interface
    /// </summary>
    [TestFixture]
    public class CarterModuleRoutesTestFixture
    {
        /// <summary>
        /// The modules that are found in the same way as the <see cref="Startup"/> and Carter find them: the public,
        /// concrete classes of the CometServer that are an <see cref="ICarterModule"/>
        /// </summary>
        private static readonly Type[] ModuleTypes = typeof(Startup).Assembly.GetExportedTypes()
            .Where(type => typeof(ICarterModule).IsAssignableFrom(type) && type.IsClass && !type.IsAbstract)
            .OrderBy(type => type.Name)
            .ToArray();

        [Test]
        public void VerifyThatTheExpectedModulesAreFound()
        {
            var expectedModules = new[]
            {
                "AuthenticationModule",
                "CometTasksModule",
                "EngineeringModelApi",
                "ExchangeFileExportApi",
                "ExchangeFileImportApi",
                "HealthModule",
                "RootModule",
                "SiteDirectoryApi",
                "UsernameModule"
            };

            Assert.That(ModuleTypes.Select(x => x.Name), Is.EqualTo(expectedModules));
        }

        [Test]
        public void VerifyThatTheModulesAddTheExpectedRoutesWithTheExpectedAuthorization()
        {
            var expectedRoutes = new[]
            {
                "GET / [Anonymous]",
                "GET /auth/schemes [no authorization]",
                "GET /health/startup [Anonymous]",
                "GET /healthz [Anonymous]",
                "GET /ready [Anonymous]",
                "GET /tasks [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "GET /tasks/{taskId:guid} [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "GET /username [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "GET EngineeringModel/* [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "GET EngineeringModel/{*path} [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "GET EngineeringModel/{ids:EnumerableOfGuid} [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "GET SiteDirectory [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "GET SiteDirectory/{*path} [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "POST /Data/Exchange [no authorization]",
                "POST /Data/Import [no authorization]",
                "POST /Data/Restore [no authorization]",
                "POST /export [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "POST /login [no authorization]",
                "POST /logout [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "POST /refresh [no authorization]",
                "POST /tasks/{taskId:guid} [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "POST EngineeringModel/{engineeringModelIid:guid}/iteration/{iterationIid:guid} [Basic,ExternalJwtBearer,LocalJwtBearer]",
                "POST SiteDirectory/{iid:guid} [Basic,ExternalJwtBearer,LocalJwtBearer]"
            };

            var builder = WebApplication.CreateBuilder();

            // the route handlers take services as parameters, which minimal APIs only bind when they are registered
            // services. They are never resolved here: the routes are only built, not called
            foreach (var serviceType in QueryServiceInterfaces())
            {
                builder.Services.Add(new ServiceDescriptor(serviceType, _ => throw new InvalidOperationException("not resolved by this test"), ServiceLifetime.Scoped));
            }

            var application = builder.Build();

            foreach (var moduleType in ModuleTypes)
            {
                CreateModule(moduleType).AddRoutes(application);
            }

            var routes = ((IEndpointRouteBuilder)application).DataSources
                .SelectMany(x => x.Endpoints)
                .OfType<RouteEndpoint>()
                .Select(DescribeRoute)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();

            Assert.That(routes, Is.EqualTo(expectedRoutes), string.Join(Environment.NewLine, routes));
        }

        /// <summary>
        /// Describes a route as its HTTP method, its pattern and the authorization policies it requires
        /// </summary>
        /// <param name="endpoint">
        /// The <see cref="RouteEndpoint"/> of the route
        /// </param>
        /// <returns>
        /// The description
        /// </returns>
        private static string DescribeRoute(RouteEndpoint endpoint)
        {
            var httpMethods = string.Join(",", endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []);
            var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(x => x.Policy).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var authorization = policies.Count == 0 ? "no authorization" : string.Join(",", policies);

            return $"{httpMethods} {endpoint.RoutePattern.RawText} [{authorization}]";
        }

        /// <summary>
        /// Queries the interfaces of the CometServer and of the CDP4-COMET assemblies it uses, which are the services
        /// that the route handlers can take as a parameter
        /// </summary>
        /// <returns>
        /// The interfaces
        /// </returns>
        private static IEnumerable<Type> QueryServiceInterfaces()
        {
            var cometServerAssembly = typeof(Startup).Assembly;

            var assemblies = cometServerAssembly.GetReferencedAssemblies()
                .Where(x => x.Name.StartsWith("CDP4", StringComparison.Ordinal))
                .Select(Assembly.Load)
                .Append(cometServerAssembly);

            return assemblies.SelectMany(x => x.GetExportedTypes()).Where(x => x.IsInterface && !x.IsGenericTypeDefinition);
        }

        /// <summary>
        /// Creates a module with mocked services
        /// </summary>
        /// <param name="moduleType">
        /// The <see cref="Type"/> of the module
        /// </param>
        /// <returns>
        /// The <see cref="ICarterModule"/>
        /// </returns>
        private static ICarterModule CreateModule(Type moduleType)
        {
            var constructor = moduleType.GetConstructors().OrderByDescending(x => x.GetParameters().Length).First();

            var arguments = constructor.GetParameters().Select(x => CreateService(x.ParameterType)).ToArray();

            return (ICarterModule)constructor.Invoke(arguments);
        }

        /// <summary>
        /// Creates a service for the constructor of a module
        /// </summary>
        /// <param name="serviceType">
        /// The <see cref="Type"/> of the service
        /// </param>
        /// <returns>
        /// The service
        /// </returns>
        private static object CreateService(Type serviceType)
        {
            if (serviceType == typeof(IAppConfigService))
            {
                // the routes of the HealthModule are added with the hosts of the configuration
                var appConfigService = new Mock<IAppConfigService>();
                appConfigService.Setup(x => x.AppConfig).Returns(new AppConfig());

                return appConfigService.Object;
            }

            if (serviceType == typeof(ILoggerFactory))
            {
                return NullLoggerFactory.Instance;
            }

            if (serviceType.IsGenericType && serviceType.GetGenericTypeDefinition() == typeof(ILogger<>))
            {
                var nullLoggerType = typeof(NullLogger<>).MakeGenericType(serviceType.GetGenericArguments());

                return nullLoggerType.GetField(nameof(NullLogger<object>.Instance)).GetValue(null);
            }

            var mock = (Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(serviceType));

            return mock.Object;
        }
    }
}
