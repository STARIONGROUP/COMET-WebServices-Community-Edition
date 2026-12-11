// --------------------------------------------------------------------------------------------------------------------
// <copyright file="AuthenticationPluginInjectorTestFixture.cs" company="Starion Group S.A.">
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

namespace CometServer.Tests.Authorization
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Reflection;

    using CometServer.Authentication;
    using CometServer.Configuration;

    using Microsoft.Extensions.Logging;

    using Moq;

    using NUnit.Framework;

    /// <summary>
    /// Test fixture for the <see cref="AuthenticationPluginInjector"/> class
    /// </summary>
    [TestFixture]
    public class AuthenticationPluginInjectorTestFixture
    {
        private const string ValidConfig = """
                                           {
                                             "AuthenticatorConnectorProperties": [{
                                               "Rank": 0,
                                               "IsEnabled": true,
                                               "Name": "Basic Authentication",
                                               "Description": "Test connector"
                                             }]
                                           }
                                           """;

        private Mock<ILogger<AuthenticationPluginInjector>> logger;

        private string pluginFolder;

        private AuthenticationPluginInjector authenticationPluginInjector;

        [SetUp]
        public void SetUp()
        {
            this.logger = new Mock<ILogger<AuthenticationPluginInjector>>();
            this.logger.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);

            // a folder of its own per test: a loaded plugin assembly stays locked until the process ends
            this.pluginFolder = Path.Combine(TestContext.CurrentContext.TestDirectory, "AuthenticationPluginInjectorTests", Guid.NewGuid().ToString("N"), "Authentication");
        }

        [TearDown]
        public void TearDown()
        {
            this.authenticationPluginInjector?.Dispose();
            this.authenticationPluginInjector = null;

            try
            {
                Directory.Delete(Path.GetDirectoryName(this.pluginFolder)!, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // the plugin assembly is still loaded, it is removed with the test output
            }
        }

        [Test]
        public void Verify_that_the_AuthenticationPluginInjector_can_be_constructed()
        {
            Directory.CreateDirectory(Path.Combine(TestContext.CurrentContext.TestDirectory, "Authentication"));

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object);

            Assert.That(this.authenticationPluginInjector.Plugins, Is.Empty);
            Assert.That(this.authenticationPluginInjector.Connectors, Is.Empty);
            Assert.That(this.authenticationPluginInjector.LoadErrors, Is.Empty);
        }

        [Test]
        public void Verify_that_a_valid_plugin_is_loaded_and_reports_no_problems()
        {
            this.CreatePlugin("CDP4Database", ValidConfig);

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            Assert.Multiple(() =>
            {
                Assert.That(this.authenticationPluginInjector.Plugins, Has.Count.EqualTo(1));
                Assert.That(this.authenticationPluginInjector.Connectors.Single().Properties.IsEnabled, Is.True);
                Assert.That(this.authenticationPluginInjector.LoadErrors, Is.Empty);
                Assert.That(this.authenticationPluginInjector.DescribeProblems(CreateAuthenticationConfig(true, true)), Is.Empty);
            });
        }

        [Test]
        public void Verify_that_a_missing_plugin_folder_is_a_problem_when_basic_or_local_jwt_authentication_is_enabled()
        {
            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            Assert.That(this.authenticationPluginInjector.LoadErrors, Is.Empty);

            var basicProblems = this.authenticationPluginInjector.DescribeProblems(CreateAuthenticationConfig(true, false)).ToList();
            var localJwtProblems = this.authenticationPluginInjector.DescribeProblems(CreateAuthenticationConfig(false, true)).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(basicProblems, Has.Count.EqualTo(1));
                Assert.That(basicProblems.Single(), Does.StartWith($"No authentication plugin was found in '{this.pluginFolder}'"));
                Assert.That(basicProblems.Single(), Does.Contain(Path.Combine(this.pluginFolder, "CDP4Database")));
                Assert.That(localJwtProblems, Is.EqualTo(basicProblems));
            });
        }

        [Test]
        public void Verify_that_a_missing_plugin_is_not_a_problem_when_neither_basic_nor_local_jwt_authentication_is_enabled()
        {
            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            Assert.That(this.authenticationPluginInjector.DescribeProblems(CreateAuthenticationConfig(false, false)), Is.Empty);
        }

        [Test]
        public void Verify_that_a_plugin_without_an_enabled_connector_is_a_problem()
        {
            this.CreatePlugin("CDP4Database", ValidConfig.Replace("\"IsEnabled\": true", "\"IsEnabled\": false"));

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            var problems = this.authenticationPluginInjector.DescribeProblems(CreateAuthenticationConfig(true, true)).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(this.authenticationPluginInjector.LoadErrors, Is.Empty);
                Assert.That(problems, Has.Count.EqualTo(1));
                Assert.That(problems.Single(), Does.StartWith("None of the authentication connectors is enabled (COMET Database Authenticator)"));
                Assert.That(problems.Single(), Does.Contain("Set IsEnabled to true"));
                Assert.That(this.authenticationPluginInjector.DescribeProblems(CreateAuthenticationConfig(false, false)), Is.Empty);
            });
        }

        [Test]
        public void Verify_that_a_config_file_that_is_not_valid_json_is_reported_with_its_location()
        {
            var folder = this.CreatePlugin("CDP4Database", "{ \"AuthenticatorConnectorProperties\": [ { \"Rank\": 0, ");

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            this.AssertSingleLoadError(folder, $"Configuration file {Path.Combine(folder, "config.json")} is not valid JSON: ");
        }

        [Test]
        public void Verify_that_a_config_file_without_connectors_is_reported()
        {
            var folder = this.CreatePlugin("CDP4Database", "{}");

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            this.AssertSingleLoadError(folder, $"Configuration file {Path.Combine(folder, "config.json")} holds invalid settings");
        }

        [Test]
        public void Verify_that_a_missing_config_file_is_reported_with_its_location()
        {
            var folder = this.CreatePlugin("CDP4Database", null);

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            this.AssertSingleLoadError(folder, $"Configuration file not found ({Path.Combine(folder, "config.json")})");
        }

        [Test]
        public void Verify_that_an_assembly_that_cannot_be_loaded_is_reported()
        {
            var folder = Path.Combine(this.pluginFolder, "CDP4Database");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "CDP4DatabaseAuthentication.dll"), "not an assembly");

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            this.AssertSingleLoadError(folder, "CDP4DatabaseAuthentication.dll");
        }

        [Test]
        public void Verify_that_a_folder_without_a_plugin_is_reported()
        {
            var folder = Path.Combine(this.pluginFolder, "Empty");
            Directory.CreateDirectory(folder);

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            Assert.That(this.authenticationPluginInjector.LoadErrors, Is.EqualTo(new[]
            {
                $"The folder '{folder}' holds no authentication plugin: it has no assembly with an IAuthenticatorPlugin. Remove the folder, or install the plugin in it"
            }));
        }

        [Test]
        public void Verify_that_a_plugin_that_cannot_be_loaded_does_not_stop_the_other_plugins_from_loading()
        {
            this.CreatePlugin("CDP4Database", ValidConfig);
            var brokenFolder = this.CreatePlugin("Broken", "{}");

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            var problems = this.authenticationPluginInjector.DescribeProblems(CreateAuthenticationConfig(true, true)).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(this.authenticationPluginInjector.Plugins, Has.Count.EqualTo(1));
                Assert.That(this.authenticationPluginInjector.LoadErrors, Has.Count.EqualTo(1));
                Assert.That(this.authenticationPluginInjector.LoadErrors.Single(), Does.StartWith($"The authentication plugin in '{brokenFolder}' could not be loaded"));
                Assert.That(problems, Is.EqualTo(this.authenticationPluginInjector.LoadErrors));
            });
        }

        [Test]
        public void Verify_that_a_load_error_logs_its_stack_trace_at_debug_level_only()
        {
            this.CreatePlugin("CDP4Database", "{}");

            this.authenticationPluginInjector = new AuthenticationPluginInjector(this.logger.Object, this.pluginFolder);

            this.logger.Verify(x => x.Log(LogLevel.Debug, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsNotNull<Exception>(), It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
            this.logger.Verify(x => x.Log(It.Is<LogLevel>(level => level > LogLevel.Debug), It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsNotNull<Exception>(), It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Never);
        }

        [Test]
        public void Verify_that_the_load_error_reason_is_the_exception_of_the_plugin_without_a_trailing_full_stop()
        {
            var fileNotFound = new FileNotFoundException("Configuration file not found.", "config.json");
            var wrapped = new TargetInvocationException(new Autofac.Core.DependencyResolutionException("An exception was thrown while activating the plugin.", fileNotFound));

            Assert.Multiple(() =>
            {
                Assert.That(AuthenticationPluginInjector.GetLoadErrorReason(wrapped), Is.EqualTo("Configuration file not found (config.json)"));
                Assert.That(AuthenticationPluginInjector.GetLoadErrorReason(new InvalidOperationException("outer", new InvalidOperationException("inner."))), Is.EqualTo("outer"));
            });
        }

        /// <summary>
        /// Creates a plugin folder with the CDP4DatabaseAuthentication plugin and the specified config.json
        /// </summary>
        /// <param name="name">
        /// The name of the plugin folder
        /// </param>
        /// <param name="config">
        /// The content of the config.json, or null to leave it out
        /// </param>
        /// <returns>
        /// The plugin folder
        /// </returns>
        private string CreatePlugin(string name, string config)
        {
            var folder = Path.Combine(this.pluginFolder, name);
            Directory.CreateDirectory(folder);

            File.Copy(Path.Combine(TestContext.CurrentContext.TestDirectory, "CDP4DatabaseAuthentication.dll"), Path.Combine(folder, "CDP4DatabaseAuthentication.dll"));

            if (config != null)
            {
                File.WriteAllText(Path.Combine(folder, "config.json"), config);
            }

            return folder;
        }

        /// <summary>
        /// Asserts that one plugin folder could not be loaded, and that the load error names the folder and the reason
        /// </summary>
        /// <param name="folder">
        /// The plugin folder
        /// </param>
        /// <param name="reason">
        /// A part of the reason the load error must contain
        /// </param>
        private void AssertSingleLoadError(string folder, string reason)
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.authenticationPluginInjector.Plugins, Is.Empty);
                Assert.That(this.authenticationPluginInjector.LoadErrors, Has.Count.EqualTo(1));
                Assert.That(this.authenticationPluginInjector.LoadErrors.Single(), Does.StartWith($"The authentication plugin in '{folder}' could not be loaded: "));
                Assert.That(this.authenticationPluginInjector.LoadErrors.Single(), Does.Contain(reason));
                Assert.That(this.authenticationPluginInjector.LoadErrors.Single(), Does.Not.Contain(".."));

                // the load error explains the problem, no second problem claims that no plugin was found
                Assert.That(this.authenticationPluginInjector.DescribeProblems(CreateAuthenticationConfig(true, true)), Is.EqualTo(this.authenticationPluginInjector.LoadErrors));
            });
        }

        /// <summary>
        /// Creates an <see cref="AuthenticationConfig"/> with the specified schemes enabled
        /// </summary>
        /// <param name="isBasicEnabled">
        /// A value indicating whether Basic authentication is enabled
        /// </param>
        /// <param name="isLocalJwtEnabled">
        /// A value indicating whether local JWT authentication is enabled
        /// </param>
        /// <returns>
        /// The <see cref="AuthenticationConfig"/>
        /// </returns>
        private static AuthenticationConfig CreateAuthenticationConfig(bool isBasicEnabled, bool isLocalJwtEnabled)
        {
            var authenticationConfig = new AuthenticationConfig();
            authenticationConfig.BasicAuthenticationConfig.IsEnabled = isBasicEnabled;
            authenticationConfig.LocalJwtAuthenticationConfig.IsEnabled = isLocalJwtEnabled;
            authenticationConfig.ExternalJwtAuthenticationConfig.IsEnabled = !isBasicEnabled && !isLocalJwtEnabled;

            return authenticationConfig;
        }
    }
}
