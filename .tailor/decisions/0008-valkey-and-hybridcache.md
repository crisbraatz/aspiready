# 8. Use Valkey with HybridCache

Status: Accepted · 2026-12-01

## Context
The system needs a distributed cache and atomic counters for rate limiting, under an open-source license.

## Decision
Valkey 9.2.1 (BSD-3-Clause, image `valkey:9.2.1`) as the L2 store, with
`Microsoft.Extensions.Caching.Hybrid` 10.11.1 (L1 memory plus L2 Valkey), `Microsoft.Extensions.Caching.StackExchangeRedis`
10.0.15 and `StackExchange.Redis` 3.4.35. Rate-limit counters are atomic operations in Valkey.

## Alternatives
- Redis 8.12: rejected because of its license terms; Valkey is protocol compatible.
- In-memory cache only: rejected because it breaks with more than one replica.

## Consequences
- The standard Redis client packages are used against Valkey.
- Cached data must tolerate loss; Valkey is not a source of truth.
