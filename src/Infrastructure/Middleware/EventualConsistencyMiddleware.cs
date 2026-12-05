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

            var raisedByRequest = domainEvents.ToArray();
            var isRetry = false;
            var strategy = dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteInTransactionAsync(async () =>
            {
                // A retry follows a rollback, so it starts again from the request's own events, without what
                // the failed attempt's handlers queued or left in the change tracker
                if (isRetry)
                {
                    dbContext.ChangeTracker.Clear();
                    domainEvents.Clear();
                    foreach (var domainEvent in raisedByRequest)
                        domainEvents.Enqueue(domainEvent);
                }

                isRetry = true;

                await PublishEvents(domainEvents, publisher);
            },
            // Whether a failed commit went through is unknown, so the handlers run again (at-least-once)
            verifySucceeded: () => Task.FromResult(false));
        });

        await _next(context);
    }

    private static async Task PublishEvents(Queue<IDomainEvent> domainEvents, IPublisher publisher)
    {
        try
        {
            // Handlers can raise further events, which join the same queue
            while (domainEvents.TryDequeue(out var nextEvent))
                await publisher.Publish(nextEvent);
        }
        // ReSharper disable once RedundantCatchClause
        catch (EventualConsistencyException)
        {
            // NOTE: Rethrown so the failure is logged; there is no compensation logic yet
            throw;
        }
    }
}