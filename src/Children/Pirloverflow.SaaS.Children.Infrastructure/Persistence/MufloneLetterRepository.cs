using System.Diagnostics;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Muflone;
using Muflone.Core;
using Muflone.Persistence;
using Muflone.Persistence.Sql.Persistence;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure.Serialization;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class MufloneLetterRepository(
    EventStoreRepository writer,
    MufloneLetterEventReader reader) : IRepository
{
    public async Task<TAggregate?> GetByIdAsync<TAggregate>(
        IDomainId id,
        CancellationToken cancellationToken)
        where TAggregate : class, IAggregate
    {
        EnsureSupportedAggregate<TAggregate>();
        var letter = await reader.ReadAsync(id, null, cancellationToken);
        return letter is null ? null : (TAggregate)(IAggregate)letter;
    }

    public async Task<TAggregate?> GetByIdAsync<TAggregate>(
        IDomainId id,
        long version,
        CancellationToken cancellationToken)
        where TAggregate : class, IAggregate
    {
        EnsureSupportedAggregate<TAggregate>();
        var letter = await reader.ReadAsync(id, version, cancellationToken);
        return letter is null ? null : (TAggregate)(IAggregate)letter;
    }

    public Task SaveAsync(
        IAggregate aggregate,
        Guid commitId,
        CancellationToken cancellationToken) =>
        SaveCoreAsync(aggregate, commitId, null, cancellationToken);

    public Task SaveAsync(
        IAggregate aggregate,
        Guid commitId,
        Action<IDictionary<string, object>> updateHeaders,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(updateHeaders);
        return SaveCoreAsync(aggregate, commitId, updateHeaders, cancellationToken);
    }

    public void Dispose()
    {
    }

    private async Task SaveCoreAsync(
        IAggregate aggregate,
        Guid commitId,
        Action<IDictionary<string, object>>? updateHeaders,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        if (aggregate is not Letter letter
            || commitId == Guid.Empty
            || letter.RequestId != commitId
            || letter.LetterId is null
            || letter.Id is null
            || letter.Id.Value != letter.LetterId.Value)
        {
            throw new ArgumentException("Only a valid letter registration can be saved.", nameof(aggregate));
        }

        var registered = ((IAggregate)letter).GetUncommittedEvents()
            .Cast<object>()
            .SingleOrDefault() as LetterRegistered
            ?? throw new InvalidOperationException("The letter must contain exactly one uncommitted registration event.");
        if (registered.RequestId != commitId
            || registered.AggregateId.Value != letter.LetterId.Value
            || registered.MessageId == Guid.Empty
            || registered.StreamVersion != 1
            || registered.Version != 1)
        {
            throw new InvalidOperationException("The letter registration event is inconsistent with its aggregate.");
        }

        try
        {
            await writer.SaveAsync(
                letter,
                commitId,
                headers =>
                {
                    updateHeaders?.Invoke(headers);
                    AddOrValidate(headers, "CommitId", commitId);
                    AddOrValidate(headers, "DomainEventId", registered.MessageId);
                    AddOrValidate(headers, "PayloadFormat", MufloneLetterEventReader.PayloadFormat);
                    AddOrValidate(headers, "SchemaVersion", MufloneLetterEventReader.SchemaVersion);
                    if (Activity.Current is { } activity)
                    {
                        AddOrValidate(headers, "TraceParent", activity.Id!);
                        if (activity.TraceStateString is { } traceState)
                        {
                            AddOrValidate(headers, "TraceState", traceState);
                        }
                    }

                    ValidateTraceHeaders(headers);
                },
                cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new LetterRegistrationPersistenceException(
                LetterRegistrationWriteFailure.Unknown,
                exception);
        }
        catch (DbUpdateException exception)
        {
            throw new LetterRegistrationPersistenceException(
                LetterRegistrationWriteFailure.RollbackCandidate,
                exception);
        }
        catch (DbException exception)
        {
            throw new LetterRegistrationPersistenceException(
                LetterRegistrationWriteFailure.Unknown,
                exception);
        }
    }

    private static void EnsureSupportedAggregate<TAggregate>()
        where TAggregate : class, IAggregate
    {
        if (typeof(TAggregate) != typeof(Letter))
        {
            throw new NotSupportedException($"Aggregate type '{typeof(TAggregate).FullName}' is not supported.");
        }
    }

    private static void AddOrValidate(
        IDictionary<string, object> headers,
        string key,
        object expectedValue)
    {
        if (!headers.TryGetValue(key, out var actual))
        {
            headers.Add(key, expectedValue);
            return;
        }

        var isExpected = expectedValue switch
        {
            Guid expectedGuid => actual switch
            {
                Guid actualGuid => actualGuid == expectedGuid,
                string actualString => Guid.TryParse(actualString, out var parsed) && parsed == expectedGuid,
                _ => false
            },
            int expectedInteger => actual switch
            {
                int actualInteger => actualInteger == expectedInteger,
                long actualLong => actualLong == expectedInteger,
                string actualString => int.TryParse(actualString, out var parsed) && parsed == expectedInteger,
                _ => false
            },
            string expectedString => actual is string actualString
                && string.Equals(actualString, expectedString, StringComparison.Ordinal),
            _ => Equals(actual, expectedValue)
        };
        if (!isExpected)
        {
            throw new ArgumentException($"The reserved event metadata '{key}' cannot be overridden.");
        }
    }

    private static void ValidateTraceHeaders(IDictionary<string, object> headers)
    {
        var traceParent = headers.TryGetValue("TraceParent", out var parent) ? parent as string : null;
        var traceState = headers.TryGetValue("TraceState", out var state) ? state as string : null;
        if (traceParent is null)
        {
            if (traceState is not null)
            {
                throw new ArgumentException("TraceState cannot be supplied without TraceParent.");
            }

            return;
        }

        if (!ActivityContext.TryParse(traceParent, traceState, isRemote: true, out _))
        {
            throw new ArgumentException("The event trace metadata is invalid.");
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        for (var current = exception.InnerException; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: 2601 or 2627 })
            {
                return true;
            }
        }

        return false;
    }
}
