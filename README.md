![opp-server2](opp-server2.png)

[![Build Perpetuum.Server Service v2](https://github.com/OpenPerpetuum/PerpetuumServer2/actions/workflows/dotnet.yml/badge.svg?branch=develop)](https://github.com/OpenPerpetuum/PerpetuumServer2/actions/workflows/dotnet.yml)

# The Open Perpetuum Server 2

This fork adds a native .NET 8 Linux console/container host, deterministic
P36.8 deployment support, the Perpetuum AI autonomous-player stack, and the
mentor/onboarding experience. All added gameplay automation is disabled by
default.

See [the Linux deployment and configuration guide](docs/linux.md).
That guide also documents the external normal-protocol population provisioner
used to create dedicated Population Lab characters without admin or SQL
fixtures.
