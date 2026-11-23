![CDP4-COMET-Logo](https://raw.githubusercontent.com/STARIONGROUP/COMET-WebServices-Community-Edition/master/COMET-Community-Edition.jpg)

## Introduction

The CDP4-COMET Webservices is the Starion Group **Concurrent Design** REST API based on ECSS-E-TM-10-25. COMET is the Starion Group Concurrent Design Solution that allows a team of engineers to perform Concurrent Design. COMET is an implementation of ECSS-E-TM-10-25A Annex A and C. ECSS-E-TM-10-25A Annex A is the so-called master model that is expressed in UML. ECSS-E-TM-10-25A Annex C describes the REST API. 

Read the [Wiki](https://github.com/STARIONGROUP/COMET-WebServices-Community-Edition/wiki) for detailed information on installation, architecture and much more.

Please find a description of the REST API [here](https://github.com/STARIONGROUP/COMET-WebServices-Community-Edition/wiki/ICD).

![CDP4-COMET-Architecture](https://raw.githubusercontent.com/STARIONGROUP/COMET-WebServices-Community-Edition/master/architecture.png)

## Concurrent Design

The Concurrent Design method is an approach to design activities in which all design disciplines and stakeholders are brought together to create an integrated design in a collaborative way of working.

The Concurrent Design method brings many advantages to the early design phase by providing a structure for this otherwise chaotic phase. Many design concepts have been implemented in the Concurrent Design method to help a team of stakeholders perform their task. The design work is done in collocated sessions with all stakeholders involved and present, creating an integrated design and enabling good communication and exchange of information between team members.

To read more about Concurrent Design and how to use the COMET IME Desktop application to perform concurrent design please read our documentation at https://www.stariongroup.eu/document/cdp4-comet-manual/

## Build Status

GitHub actions are used to build and test the library

Branch | Build Status
------- | :------------
Master | ![Build Status](https://github.com/STARIONGROUP/COMET-WebServices-Community-Edition/actions/workflows/CodeQuality.yml/badge.svg?branch=master)
Development | ![Build Status](https://github.com/STARIONGROUP/COMET-WebServices-Community-Edition/actions/workflows/CodeQuality.yml/badge.svg?branch=development)

## GitHub Statistics

![GitHub Downloads](https://img.shields.io/github/downloads/STARIONGROUP/COMET-WebServices-Community-Edition/total.svg)
![GitHub issues](https://img.shields.io/github/issues/STARIONGROUP/COMET-WebServices-Community-Edition.svg)
![GitHub issues](https://img.shields.io/github/issues-pr/STARIONGROUP/COMET-WebServices-Community-Edition.svg)
![GitHub Commit Activity](https://img.shields.io/github/commit-activity/t/STARIONGROUP/COMET-WebServices-Community-Edition.svg)
![GitHub Contrinutors](https://img.shields.io/github/contributors/STARIONGROUP/COMET-WebServices-Community-Edition.svg)
![GitHub release dates](https://img.shields.io/github/release-date/STARIONGROUP/COMET-WebServices-Community-Edition.svg)
![GitHub release](https://img.shields.io/github/release/STARIONGROUP/COMET-WebServices-Community-Edition.svg)

## SonarQube Status:

[![SonarCloud](https://sonarcloud.io/images/project_badges/sonarcloud-white.svg)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)

[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=code_smells)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=bugs)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=coverage)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Duplicated Lines (%)](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=duplicated_lines_density)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Lines of Code](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=ncloc)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Maintainability Rating](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=sqale_rating)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Reliability Rating](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=reliability_rating)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Security Rating](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=security_rating)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Technical Debt](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=sqale_index)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition&metric=vulnerabilities)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_CDP4-COMET-WebServices-Community-Edition)

## COMET-SDK

The COMET Webservices make use of the [COMET-SDK](https://github.com/STARIONGROUP/COMET-SDK-Community-Edition).

## Web Framework

The COMET Webservices are built on top of the [Carter](https://github.com/CarterCommunity/Carter). Carter is a framework that is a thin layer of extension methods and functionality over ASP.NET Core allowing the code to be more explicit and most importantly more enjoyable.

## ecss-10-25-annexc-integration-tests

The ECSS-E-TM-10-25 Annex C integration tests are used to validate the correctness of the implementation. These integration tests are available on [Github](https://github.com/STARIONGROUP/ecss-10-25-annexc-integration-tests)

In-repository integration tests that run the API against a PostgreSQL Docker container are in `CometServer.IntegrationTests`, see its [README](CometServer.IntegrationTests/README.md).

## Build and Deploy using Docker

The CDP4-COMET-Webservices solution is built using docker and the result is a Docker container ready to be deployed (or pushed to Docker Hub).

Two scripts are provided to create a docker image:
  - `docker-build-local.sh`: creates an image that can be run locally with `docker run -p 5000:5000 -it -d --name cdp4-services-community-edition --network cdp4-comet stariongroup/comet-webservices-community-edition:10.0.0`
  - `docker-build-attested.sh`: creates an image that is attested and includes an SBOM. This is immediately pushed to docker hub

> both scripts need to be run from a linux command line (like the console in GitExtensions)

Before pushing an image, `docker-verify-tls.sh` verifies it against a PostgreSQL server that only accepts TLS connections, with the same checks as the CI workflow. It creates throw-away certificates, starts the database (in RAM) and the image with `Backtier:SslMode` `VerifyFull`, seeds the database from the integration test repository, checks the log for a verified TLS connection, and checks that a wrong CA and `SslMode` `Disable` stop the API:

```bash
./docker-verify-tls.sh stariongroup/comet-webservices-community-edition:<version> ../ecss-10-25-annexc-integration-tests
```

The API is left running on `http://localhost:5000`, so the [integration test suite](https://github.com/STARIONGROUP/ecss-10-25-annexc-integration-tests) can be run against it afterwards. Remove the containers with `docker rm -f comet-api comet-db && docker volume rm comet-db-tls`.

### TLS between the WebServices and PostgreSQL

`docker-compose-db-tls.yml` runs the WebServices with a PostgreSQL database that only accepts TLS connections. The WebServices connect with `Backtier:SslMode` `VerifyFull`, which verifies the certificate chain and the host name (`comet-db`) of the database server. The certificates are read from the `certs` folder, which is not committed:

```bash
./docker-create-test-certificates.sh     # test CA and server certificate for comet-db in ./certs
compose.bat dbtls                        # or: DB_POSTGRESPASSWORD=<password> docker compose -f docker-compose-db-tls.yml up -d
compose.bat dbtlsdown                    # or: docker compose -f docker-compose-db-tls.yml down
```

Create the certificates before the first start. When `certs` is missing, `docker compose` on Linux stops with `bind source path does not exist`, but Docker Desktop on Windows and macOS creates empty folders `certs` and `certs/ca.crt` instead and the WebServices stop with `The file '/app/certs/db-ca.crt' configured in Backtier:RootCertificate does not exist`: stop the containers, remove the `certs` folder and run `docker-create-test-certificates.sh` again. `compose.bat dbtls` checks for the certificates before it starts the containers.

For production, put the certificates of your organisation's CA in `certs` with the same file names (`ca.crt`, `server.crt`, `server.key`, `pg_hba.conf`), and change the default passwords. The image version is set with `WEBSERVICES_VERSION` (default `11.0.0`, the first version with TLS support). See the [TLS between WebServices and PostgreSQL](https://github.com/STARIONGROUP/COMET-WebServices-Community-Edition/wiki/TLS-PostgreSQL) wiki page for the settings, the PostgreSQL side and the log messages.

## Software Bill of Materials (SBOM) and Provenance

As part of our commitment to security, transparency, and traceability, this Docker image includes a Software Bill of Materials (SBOM) and Provenance information. These are automatically generated during the build process, providing detailed insights into the components, their licenses, versions, and the integrity of the image itself.
What is Included:

### SBOM (Software Bill of Materials):

  - A comprehensive list of all open-source and third-party components included in this Docker image.
  - Tracks software dependencies, licenses, and versions.
  - Helps with vulnerability management by allowing users to quickly identify potential risks tied to specific components.

### Provenance:

  - A record of the image's origin and build process, providing traceability and assurance regarding the integrity of the image.
  - This ensures that the image was built using the declared sources and under the specified conditions, helping verify its authenticity and consistency.

### Why SBOM and Provenance?

  - Improved Transparency: Provides full visibility into the open-source and third-party components included in the image.
  - Security Assurance: Enables easier tracking of vulnerabilities associated with specific components, promoting proactive security measures.
  - Compliance: Ensures adherence to licensing requirements and simplifies audits of dependencies and build processes.
  - Image Integrity: Provenance guarantees that the image is built as expected, without unauthorized modifications.

## License

The COMET Webservices Community Edition are provided to the community under the GNU Affero General Public License. The COMET Community Edition relies on open source and proprietary licensed components. Some of these components have a license that is not compatible with the GPL or AGPL. For these components Additional permission under GNU GPL version 3 section 7 are granted. See the license files for the details. The license can be found [here](LICENSE).

The [Starion Group](https://www.stariongroup.eu) also provides the [COMET Web Services Enterprise Edition](https://github.com/STARIONGROUP/COMET-WebServices-Community-Edition/wiki/COMET-Web-Services-Enterprise-Edition) which comes with commercial support and more features. [Contact](https://www.stariongroup.eu/contact) us for more details.

## Contributions

Contributions to the code-base are welcome. However, before we can accept your contributions we ask any contributor to sign the Contributor License Agreement (CLA) and send this digitaly signed to s.gerene@stariongroup.eu. You can find the CLA's in the CLA folder.
