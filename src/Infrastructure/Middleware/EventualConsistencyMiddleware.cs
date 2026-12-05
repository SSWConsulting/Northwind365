using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Northwind.Domain.Common.EventualConsistency;
using Northwind.Domain.Common.Interfaces;
using Northwind.Infrastructure.Persistence;

namespace Northwind.Infrastructure.Middleware;

public class EventualConsistencyMiddleware
{
    public const string DomainEventsKey = "DomainEventsKey";

    private readonly RequestDelegate _next;

    public EventualConsistencyMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IPublisher publisher, NorthwindDbContext dbContext)
    {
        context.Response.OnCompleted(async () =>
        {
            // Most requests raise no domain events, and need no transaction
            if (!context.Items.TryGetValue(DomainEventsKey, out var value) ||
                value is not Queue<IDomainEvent> { Count: > 0 } domainEvents)
                return;

            var attempted = new List<IDomainEvent>();
            var strategy = dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteInTransactionAsync(async () =>
            {
                // A retry runs in a new transaction, so the events of the failed attempt go first again
                var pending = attempted.Concat(domainEvents).ToList();
                attempted.Clear();
                domainEvents.Clear();
                foreach (var domainEvent in pending)
                    domainEvents.Enqueue(domainEvent);

                await PublishEvents(domainEvents, attempted, publisher);
            },
            // Whether a failed commit went through is unknown, so handlers run again (at-least-once)
            verifySucceeded: () => Task.FromResult(false));
        });

        await _next(context);
    }

    private static async Task PublishEvents(Queue<IDomainEvent> domainEvents, List<IDomainEvent> attempted,
        IPublisher publisher)
    {
        try
        {
            // Handlers can raise further events, which join the same queue
            while (domainEvents.TryDequeue(out var nextEvent))
            {
                attempted.Add(nextEvent);
                await publisher.Publish(nextEvent);
            }
        }
        // ReSharper disable once RedundantCatchClause
        catch (EventualConsistencyException)
        {
            // NOTE: Rethrown so the failure is logged; there is no compensation logic yet
            throw;
        }
    }
}