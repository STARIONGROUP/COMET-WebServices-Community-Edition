// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ProcessPostAfterCommitTestFixture.cs" company="Starion Group S.A.">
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
    using System.IO;
    using System.Net;
    using System.Runtime.CompilerServices;
    using System.Threading.Tasks;

    using CDP4Common.DTO;

    using CDP4DalCommon.Protocol.Tasks;

    using CDP4JsonSerializer;

    using CDP4ServicesMessaging.Services.BackgroundMessageProducers;

    using CometServer.Authorization;
    using CometServer.Configuration;
    using CometServer.Health;
    using CometServer.Helpers;
    using CometServer.Modules;
    using CometServer.Services;
    using CometServer.Services.Protocol;
    using CometServer.Tasks;

    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using Npgsql;

    using NUnit.Framework;

    /// <summary>
    /// Verifies the steps of a POST that come after its commit, in the <see cref="SiteDirectoryApi"/> and the
    /// <see cref="EngineeringModelApi"/>: the POST has been applied by then, so none of them may make the
    /// <see cref="CometTask"/> fail. A client that is told that its POST failed sends it again
    /// </summary>
    [TestFixture]
    public class ProcessPostAfterCommitTestFixture
    {
        private const int TransactionRevision = 7;

        private const string SiteDirectory = nameof(SiteDirectory);

        private const string EngineeringModel = nameof(EngineeringModel);

        private Mock<ICometTaskService> cometTaskService;

        private Mock<ICdp4TransactionManager> transactionManager;

        private Mock<IRevisionService> revisionService;

        private Mock<IBackgroundThingsMessageProducer> thingsMessageProducer;

        private Mock<IAppConfigService> appConfigService;

        private AppConfig appConfig;

        private CometTask cometTask;

        private PostRequestData postRequestData;

        private IReadOnlyList<Thing> changedThings;

        private List<string> calls;

        [SetUp]
        public void SetUp()
        {
            this.calls = [];

            this.cometTaskService = new Mock<ICometTaskService>();

            this.cometTaskService.Setup(x => x.AddOrUpdateSuccessfulTask(It.IsAny<CometTask>(), It.IsAny<int>()))
                .Callback(() => this.calls.Add(nameof(ICometTaskService.AddOrUpdateSuccessfulTask)));

            this.transactionManager = new Mock<ICdp4TransactionManager>();
            this.revisionService = new Mock<IRevisionService>();

            this.thingsMessageProducer = new Mock<IBackgroundThingsMessageProducer>();

            // the message broker is not enabled, unless a test says otherwise
            this.appConfig = new AppConfig();
            this.appConfigService = new Mock<IAppConfigService>();
            this.appConfigService.Setup(x => x.AppConfig).Returns(() => this.appConfig);

            this.cometTask = new CometTask { Id = Guid.NewGuid(), Actor = Guid.NewGuid(), StatusKind = StatusKind.PROCESSING, StartedAt = DateTime.Now };

            this.postRequestData = new PostRequestData
            {
                ContentType = ContentTypeKind.JSON,
                MethodPathName = "test",
                Version = new Version(1, 0, 0)
            };

            this.changedThings = [new Person(Guid.NewGuid(), TransactionRevision)];
        }

        [TestCase(SiteDirectory)]
        [TestCase(EngineeringModel)]
        public async Task VerifyThatACommittedPostSucceeds(string api)
        {
            var result = await this.CompleteCommittedPostAsync(api, revisionNumber: -1, isResponseAwaited: true);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.True);
                Assert.That(result.Things, Is.SameAs(this.changedThings));
            });

            this.VerifyThatTheTaskSucceeded();

            // no transaction is needed: no revision was requested
            this.transactionManager.Verify(x => x.SetupTransactionAsync(It.IsAny<Credentials>()), Times.Never);
        }

        [TestCase(SiteDirectory)]
        [TestCase(EngineeringModel)]
        public async Task VerifyThatAFailureToQueueTheThingsMessageDoesNotFailACommittedPost(string api)
        {
            // the message broker is enabled, and the producer (a strict mock) throws when the message is queued
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { { "MessageBroker:IsEnabled", "true" } }).Build();
            this.appConfig.ServiceMessagingConfig = new ServiceMessagingConfig(configuration);
            this.thingsMessageProducer = new Mock<IBackgroundThingsMessageProducer>(MockBehavior.Strict);

            var result = await this.CompleteCommittedPostAsync(api, revisionNumber: -1, isResponseAwaited: true);

            Assert.Multiple(() =>
            {
                Assert.That(this.appConfig.ServiceMessagingConfig.IsEnabled, Is.True);
                Assert.That(this.thingsMessageProducer.Invocations, Has.Count.EqualTo(1), "queueing the message was attempted");
                Assert.That(result.IsSuccess, Is.True);
                Assert.That(result.Things, Is.SameAs(this.changedThings));
            });

            this.VerifyThatTheTaskSucceeded();
        }

        [TestCase(SiteDirectory)]
        [TestCase(EngineeringModel)]
        public async Task VerifyThatTheChangesSinceARevisionAreNotReadWhenNobodyWaitsForTheResponse(string api)
        {
            var result = await this.CompleteCommittedPostAsync(api, revisionNumber: 1, isResponseAwaited: false);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.True);
                Assert.That(result.Things, Is.SameAs(this.changedThings));
            });

            this.VerifyThatTheTaskSucceeded();

            this.transactionManager.Verify(x => x.SetupTransactionAsync(It.IsAny<Credentials>()), Times.Never);
            this.revisionService.Verify(x => x.GetAsync(It.IsAny<NpgsqlTransaction>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
        }

        [TestCase(SiteDirectory)]
        [TestCase(EngineeringModel)]
        public async Task VerifyThatAFailedRevisionReadLeavesTheTaskSucceededAndAnswersThatThePostWasCommitted(string api)
        {
            var transaction = CreateTransaction();
            this.transactionManager.Setup(x => x.SetupTransactionAsync(It.IsAny<Credentials>())).ReturnsAsync(transaction);

            this.revisionService.Setup(x => x.GetAsync(transaction, It.IsAny<string>(), 1, true)).ThrowsAsync(new InvalidDataException("the database is down"));

            var result = await this.CompleteCommittedPostAsync(api, revisionNumber: 1, isResponseAwaited: true);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.IsCommittedWithoutThings, Is.True);
                Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
                Assert.That(result.ErrorTag, Is.EqualTo(PostResult.CommittedErrorTag));
                Assert.That(result.ErrorMessage, Is.EqualTo("The POST has been committed as revision 7, but the changes since revision 1 could not be read"));
            });

            this.VerifyThatTheTaskSucceeded();

            this.revisionService.Verify(x => x.GetAsync(transaction, It.IsAny<string>(), 1, true), Times.Once);
            this.transactionManager.Verify(x => x.TryDisposeTransaction(transaction), Times.Once);
        }

        private Task<PostResult> CompleteCommittedPostAsync(string api, int revisionNumber, bool isResponseAwaited)
        {
            var requestUtils = new RequestUtils { QueryParameters = new QueryParameters { RevisionNumber = revisionNumber } };
            var jsonSerializer = new Mock<ICdp4JsonSerializer>().Object;
            var credentials = new Credentials();

            if (api == SiteDirectory)
            {
                var siteDirectoryApi = new TestSiteDirectoryApi(this.appConfigService.Object, this.cometTaskService.Object, this.thingsMessageProducer.Object);

                return siteDirectoryApi.CallCompleteCommittedPostAsync(this.postRequestData, this.cometTask, requestUtils, this.transactionManager.Object, credentials,
                    this.revisionService.Object, jsonSerializer, () => isResponseAwaited, this.changedThings, this.cometTask.Actor, TransactionRevision);
            }

            var engineeringModelApi = new TestEngineeringModelApi(this.appConfigService.Object, this.cometTaskService.Object, this.thingsMessageProducer.Object);

            return engineeringModelApi.CallCompleteCommittedPostAsync(this.postRequestData, this.cometTask, requestUtils, this.transactionManager.Object, credentials,
                this.revisionService.Object, jsonSerializer, () => isResponseAwaited, this.changedThings, this.cometTask.Actor, TransactionRevision);
        }

        private void VerifyThatTheTaskSucceeded()
        {
            this.cometTaskService.Verify(x => x.AddOrUpdateSuccessfulTask(It.Is<CometTask>(task => task.Id == this.cometTask.Id), TransactionRevision), Times.Once);

            this.cometTaskService.Verify(x => x.AddOrUpdateTask(It.IsAny<CometTask>(), It.IsAny<DateTime>(), It.IsAny<StatusKind>(), It.IsAny<string>()), Times.Never,
                "a POST that has been committed must not be recorded as failed");
        }

        /// <summary>
        /// Creates a <see cref="NpgsqlTransaction"/> that is not connected to a database: using it throws
        /// </summary>
        private static NpgsqlTransaction CreateTransaction()
        {
            return (NpgsqlTransaction)RuntimeHelpers.GetUninitializedObject(typeof(NpgsqlTransaction));
        }

        /// <summary>
        /// Exposes the steps after the commit of the <see cref="SiteDirectoryApi"/>
        /// </summary>
        private sealed class TestSiteDirectoryApi(IAppConfigService appConfigService, ICometTaskService cometTaskService, IBackgroundThingsMessageProducer thingsMessageProducer)
            : SiteDirectoryApi(appConfigService, new Mock<ICometHasStartedService>().Object, new Mock<ITokenGeneratorService>().Object,
                NullLoggerFactory.Instance, thingsMessageProducer, cometTaskService, new Mock<IDataSource>().Object, null)
        {
            public Task<PostResult> CallCompleteCommittedPostAsync(PostRequestData postRequestData, CometTask cometTask, IRequestUtils requestUtils, ICdp4TransactionManager transactionManager, Credentials credentials, IRevisionService revisionService, ICdp4JsonSerializer jsonSerializer, Func<bool> isResponseAwaited, IReadOnlyList<Thing> changedThings, Guid actor, int transactionRevision)
            {
                return this.CompleteCommittedPostAsync(postRequestData, "token", cometTask, requestUtils, transactionManager, credentials, revisionService, jsonSerializer, isResponseAwaited, changedThings, actor, transactionRevision);
            }
        }

        /// <summary>
        /// Exposes the steps after the commit of the <see cref="EngineeringModelApi"/>
        /// </summary>
        private sealed class TestEngineeringModelApi(IAppConfigService appConfigService, ICometTaskService cometTaskService, IBackgroundThingsMessageProducer thingsMessageProducer)
            : EngineeringModelApi(appConfigService, new Mock<ICometHasStartedService>().Object, new Mock<ITokenGeneratorService>().Object,
                NullLoggerFactory.Instance, thingsMessageProducer, cometTaskService, new Mock<IDataSource>().Object, null)
        {
            public Task<PostResult> CallCompleteCommittedPostAsync(PostRequestData postRequestData, CometTask cometTask, IRequestUtils requestUtils, ICdp4TransactionManager transactionManager, Credentials credentials, IRevisionService revisionService, ICdp4JsonSerializer jsonSerializer, Func<bool> isResponseAwaited, IReadOnlyList<Thing> changedThings, Guid actor, int transactionRevision)
            {
                return this.CompleteCommittedPostAsync(postRequestData, "token", cometTask, requestUtils, transactionManager, credentials, revisionService, jsonSerializer, isResponseAwaited, changedThings, actor, transactionRevision, "EngineeringModel_9ec982e4_ef72_4953_aa85_b158a95d8d56");
            }
        }
    }
}
