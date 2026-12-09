using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Northwind.Domain.Categories;
using Northwind.Domain.Common.Interfaces;
using Northwind.Infrastructure.Middleware;
using Northwind.Infrastructure.Persistence;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;

namespace Northwind.WebUI.IntegrationTests.Middleware;

public class EventualConsistencyMiddlewareTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Should_NotUseTheDatabase_WhenTheRequestRaisedNoEvents()
    {
        // Arrange
        var dbContext = GetService<NorthwindDbContext>();
        var publisher = new RecordingPublisher();
        var (context, completeResponse) = CreateHttpContext();
        var sut = new EventualConsistencyMiddleware(_ => Task.CompletedTask);
        await sut.InvokeAsync(context, publisher, dbContext);

        // A disposed context throws as soon as it is used
        await dbContext.DisposeAsync();

        // Act
        var act = completeResponse;

        // Assert
        await act.Should().NotThrowAsync();
        publisher.Published.Should().BeEmpty();
    }

    [Fact]
    public async Task Should_StartAgainFromTheRequestsEvents_WhenTheTransactionIsRetried()
    {
        // Arrange
        var dbContext = GetService<NorthwindDbContext>();
        dbContext.Database.CreateExecutionStrategy().RetriesOnFailure.Should().BeTrue();

        var (context, completeResponse) = CreateHttpContext();
        var queue = new Queue<IDomainEvent>();
        var trackedWhenAttemptStarted = new List<int>();
        var failed = false;

        var publisher = new RecordingPublisher(async domainEvent =>
        {
            // Saves an entity and raises a second event, as a real handler could
            if (domainEvent is RaisedByRequest)
            {
                trackedWhenAttemptStarted.Add(dbContext.ChangeTracker.Entries().Count());
                dbContext.Add(CategoryFactory.Generate());
                await dbContext.SaveChangesAsync(CancellationToken);
                queue.Enqueue(new RaisedByHandler());
            }
            // The SQL Server execution strategy treats a timeout as transient, and retries
            else if (!failed)
            {
                failed = true;
                throw new TimeoutException();
            }
        });

        var sut = new EventualConsistencyMiddleware(httpContext =>
        {
            queue.Enqueue(new RaisedByRequest());
            httpContext.Items[EventualConsistencyMiddleware.DomainEventsKey] = queue;
            return Task.CompletedTask;
        });
        await sut.InvokeAsync(context, publisher, dbContext);

        // Act
        await completeResponse();

        // Assert
        publisher.Published.Should().Equal(
            // Rolled back
            typeof(RaisedByRequest), typeof(RaisedByHandler),
            // Retried
            typeof(RaisedByRequest), typeof(RaisedByHandler));
        trackedWhenAttemptStarted.Should().Equal(0, 0);
        queue.Should().BeEmpty();
        (await GetQueryable<Category>().CountAsync(CancellationToken)).Should().Be(1);
    }

    private static (HttpContext Context, Func<Task> CompleteResponse) CreateHttpContext()
    {
        var response = new CompletableResponseFeature();
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpResponseFeature>(response);

        return (context, response.CompleteAsync);
    }

    private sealed record RaisedByRequest : IDomainEvent;

    private sealed record RaisedByHandler : IDomainEvent;

    /// <summary>
    /// Captures the callbacks registered with <see cref="HttpResponse.OnCompleted(Func{Task})"/> so a test can run them
    /// </summary>
    private sealed class CompletableResponseFeature : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _callbacks = [];

        public override void OnCompleted(Func<object, Task> callback, object state) => _callbacks.Add((callback, state));

        public async Task CompleteAsync()
        {
            foreach (var (callback, state) in _callbacks)
                await callback(state);
        }
    }

    private sealed class RecordingPublisher(Func<IDomainEvent, Task>? handle = null) : IPublisher
    {
        public List<Type> Published { get; } = [];

        public async Task Publish(object notification, CancellationToken cancellationToken = default)
        {
            Published.Add(notification.GetType());

            if (handle is not null && notification is IDomainEvent domainEvent)
                await handle(domainEvent);
        }

        public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification => Publish((object)notification, cancellationToken);
    }
}
