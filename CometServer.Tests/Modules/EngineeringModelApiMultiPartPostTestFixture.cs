// --------------------------------------------------------------------------------------------------------------------
// <copyright file="EngineeringModelApiMultiPartPostTestFixture.cs" company="Starion Group S.A.">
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
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;

    using CDP4DalCommon.Protocol.Operations;

    using CDP4JsonSerializer;

    using CDP4ServicesMessaging.Services.BackgroundMessageProducers;

    using CometServer.Authorization;
    using CometServer.Configuration;
    using CometServer.Exceptions;
    using CometServer.Health;
    using CometServer.Helpers;
    using CometServer.Modules;
    using CometServer.Services;
    using CometServer.Services.Protocol;
    using CometServer.Tasks;

    using Microsoft.AspNetCore.Http;
    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using NUnit.Framework;

    /// <summary>
    /// Verifies that the <see cref="EngineeringModelApi"/> finds the JSON part and the file parts of a multipart POST,
    /// wherever the JSON part is in the message
    /// </summary>
    [TestFixture]
    public class EngineeringModelApiMultiPartPostTestFixture
    {
        private const string Boundary = "----Boundary";

        private const string Json = "{\"_delete\":[],\"_create\":[],\"_update\":[]}";

        private const string FileContent = "the content of the file";

        private const string JsonPart = "Content-Type: application/json\r\n\r\n" + Json;

        private const string FilePart = "Content-Type: application/octet-stream\r\nContent-Disposition: attachment; filename=\"file\"\r\n\r\n" + FileContent;

        private Mock<ICdp4JsonSerializer> jsonSerializer;

        private Mock<IFileBinaryService> fileBinaryService;

        private TestEngineeringModelApi api;

        private string deserializedJson;

        [SetUp]
        public void SetUp()
        {
            this.deserializedJson = null;

            this.jsonSerializer = new Mock<ICdp4JsonSerializer>();

            this.jsonSerializer.Setup(x => x.Deserialize<PostOperation>(It.IsAny<Stream>()))
                .Returns<Stream>(stream =>
                {
                    using var streamReader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
                    this.deserializedJson = streamReader.ReadToEnd();

                    return new PostOperation();
                });

            this.fileBinaryService = new Mock<IFileBinaryService>();
            this.fileBinaryService.Setup(x => x.CalculateHashFromStream(It.IsAny<Stream>())).Returns("HASH");

            this.api = new TestEngineeringModelApi();
        }

        [Test]
        public async Task VerifyThatTheJsonPartIsFoundWhenItIsTheFirstPart()
        {
            var postRequestData = await this.api.CallProcessPostRequestAsync(CreateRequest(JsonPart, FilePart), this.jsonSerializer.Object, this.fileBinaryService.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(postRequestData.IsMultiPart, Is.True);
                Assert.That(this.deserializedJson, Is.EqualTo(Json));
                Assert.That(ReadFiles(postRequestData), Is.EqualTo(new Dictionary<string, string> { { "HASH", FileContent } }));
            }
        }

        [Test]
        public async Task VerifyThatTheJsonPartIsFoundWhenAFilePartComesFirst()
        {
            var postRequestData = await this.api.CallProcessPostRequestAsync(CreateRequest(FilePart, JsonPart), this.jsonSerializer.Object, this.fileBinaryService.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.deserializedJson, Is.EqualTo(Json));
                Assert.That(ReadFiles(postRequestData), Is.EqualTo(new Dictionary<string, string> { { "HASH", FileContent } }));
            }
        }

        [TestCase("application/json; charset=utf-8")]
        [TestCase("Application/JSON")]
        public async Task VerifyThatTheJsonPartIsFoundByItsMediaType(string contentType)
        {
            var jsonPart = $"Content-Type: {contentType}\r\n\r\n{Json}";

            await this.api.CallProcessPostRequestAsync(CreateRequest(FilePart, jsonPart), this.jsonSerializer.Object, this.fileBinaryService.Object);

            Assert.That(this.deserializedJson, Is.EqualTo(Json));
        }

        [Test]
        public void VerifyThatAMultiPartPostWithoutAJsonPartIsABadRequest()
        {
            var partWithoutContentType = "Content-Disposition: form-data; name=\"field\"\r\n\r\nvalue";

            Assert.That(() => this.api.CallProcessPostRequestAsync(CreateRequest(FilePart, partWithoutContentType), this.jsonSerializer.Object, this.fileBinaryService.Object),
                Throws.TypeOf<BadRequestException>().With.Message.EqualTo("A multipart request must contain a JSON part"));

            Assert.That(this.deserializedJson, Is.Null);
        }

        /// <summary>
        /// Creates a multipart POST request with the given parts, in the given order
        /// </summary>
        /// <param name="parts">
        /// The parts of the message: the headers of each part, an empty line and its content
        /// </param>
        /// <returns>
        /// The <see cref="HttpRequest"/>
        /// </returns>
        private static HttpRequest CreateRequest(params string[] parts)
        {
            var message = new StringBuilder();

            foreach (var part in parts)
            {
                message.Append($"--{Boundary}\r\n{part}\r\n");
            }

            message.Append($"--{Boundary}--\r\n");

            var httpContext = new DefaultHttpContext();
            httpContext.Request.Method = "POST";
            httpContext.Request.Path = "/EngineeringModel/9ec982e4-ef72-4953-aa85-b158a95d8d56/iteration/e163c5ad-f32b-4387-b805-f4b34600bc2c";
            httpContext.Request.ContentType = $"multipart/mixed; boundary={Boundary}";
            httpContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(message.ToString()));

            return httpContext.Request;
        }

        /// <summary>
        /// Reads the content of the files that were extracted from the multipart POST
        /// </summary>
        /// <param name="postRequestData">
        /// The <see cref="PostRequestData"/> that holds the files
        /// </param>
        /// <returns>
        /// The content of each file by its hash
        /// </returns>
        private static Dictionary<string, string> ReadFiles(PostRequestData postRequestData)
        {
            var files = new Dictionary<string, string>();

            foreach (var file in postRequestData.Files)
            {
                file.Value.Seek(0, SeekOrigin.Begin);

                using var streamReader = new StreamReader(file.Value, Encoding.UTF8, leaveOpen: true);
                files.Add(file.Key, streamReader.ReadToEnd());
            }

            return files;
        }

        /// <summary>
        /// Exposes the processing of the POST request of the <see cref="EngineeringModelApi"/>
        /// </summary>
        private sealed class TestEngineeringModelApi()
            : EngineeringModelApi(new Mock<IAppConfigService>().Object, new Mock<ICometHasStartedService>().Object, new Mock<ITokenGeneratorService>().Object,
                NullLoggerFactory.Instance, new Mock<IBackgroundThingsMessageProducer>().Object, new Mock<ICometTaskService>().Object, new Mock<IDataSource>().Object, null)
        {
            public Task<PostRequestData> CallProcessPostRequestAsync(HttpRequest httpRequest, ICdp4JsonSerializer jsonSerializer, IFileBinaryService fileBinaryService)
            {
                return this.ProcessPostRequestAsync(httpRequest, new RequestUtils(), new Mock<IMetaInfoProvider>().Object, jsonSerializer, fileBinaryService);
            }
        }
    }
}
