using System.Collections.Concurrent;
using ValueCheck.Api.Models;

namespace ValueCheck.Api.Services;

/// <summary>
/// Thread-safe in-memory store for uploaded files and parse jobs. Sufficient for a
/// single-instance POC; swap for a distributed cache / database for production.
/// </summary>
public sealed class InMemoryStore
{
    private readonly ConcurrentDictionary<string, UploadedFile> _files = new();
    private readonly ConcurrentDictionary<string, ParseJob> _jobs = new();

    public void AddFile(UploadedFile file) => _files[file.FileId] = file;

    public bool TryGetFile(string fileId, out UploadedFile file) => _files.TryGetValue(fileId, out file!);

    public void AddJob(ParseJob job) => _jobs[job.ParseJobId] = job;

    public bool TryGetJob(string parseJobId, out ParseJob job) => _jobs.TryGetValue(parseJobId, out job!);
}
