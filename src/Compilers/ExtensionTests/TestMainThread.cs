// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Threading;

namespace Roslyn.Compilers.Extension.UnitTests
{
    /// <summary>
    /// A dedicated STA thread with a single-threaded synchronization context, standing in for the Visual Studio UI
    /// thread. Its <see cref="JoinableTaskContext"/> treats it as the main thread.
    /// </summary>
    internal sealed class TestMainThread : IDisposable
    {
        internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = new BlockingCollection<(SendOrPostCallback, object?)>();
        private readonly Thread _thread;
        private JoinableTaskContext? _context;

        public TestMainThread()
        {
            using var ready = new ManualResetEventSlim();
            _thread = new Thread(() =>
            {
                var synchronizationContext = new QueueSynchronizationContext(this);
                SynchronizationContext.SetSynchronizationContext(synchronizationContext);
                _context = new JoinableTaskContext(Thread.CurrentThread, synchronizationContext);
                ready.Set();
                foreach (var (callback, state) in _queue.GetConsumingEnumerable())
                {
                    callback(state);
                }
            })
            {
                IsBackground = true,
                Name = "Test main thread",
            };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            ready.Wait();
        }

        public Thread Thread => _thread;

        public JoinableTaskContext Context => _context!;

        public JoinableTaskFactory Factory => Context.Factory;

        public bool IsCurrent => Thread.CurrentThread == _thread;

        /// <summary>
        /// Starts <paramref name="function"/> on the main thread and returns its task without waiting for it there.
        /// </summary>
        public Task<T> StartOnMainThreadAsync<T>(Func<Task<T>> function)
        {
            var completion = new TaskCompletionSource<Task<T>>(TaskCreationOptions.RunContinuationsAsynchronously);
            Post(_ =>
            {
                try
                {
                    completion.SetResult(function());
                }
                catch (Exception e)
                {
                    completion.SetException(e);
                }
            }, null);
            return completion.Task.Unwrap();
        }

        public void Dispose()
        {
            _queue.CompleteAdding();
            _thread.Join(Timeout);
        }

        private void Post(SendOrPostCallback callback, object? state)
        {
            if (!_queue.IsAddingCompleted)
            {
                _queue.Add((callback, state));
            }
        }

        private sealed class QueueSynchronizationContext : SynchronizationContext
        {
            private readonly TestMainThread _owner;

            public QueueSynchronizationContext(TestMainThread owner)
                => _owner = owner;

            public override void Post(SendOrPostCallback d, object? state)
                => _owner.Post(d, state);

            public override void Send(SendOrPostCallback d, object? state)
            {
                if (_owner.IsCurrent)
                {
                    d(state);
                    return;
                }

                using var done = new ManualResetEventSlim();
                Exception? error = null;
                _owner.Post(s =>
                {
                    try
                    {
                        d(s);
                    }
                    catch (Exception e)
                    {
                        error = e;
                    }
                    finally
                    {
                        done.Set();
                    }
                }, state);
                done.Wait();
                if (error != null)
                {
                    throw error;
                }
            }

            public override SynchronizationContext CreateCopy()
                => this;
        }
    }
}
