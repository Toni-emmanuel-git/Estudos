using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

public class LogEntry
{
    public DateTime Timestamp { get; set; }
    public string Level { get; set; }
    public string Message { get; set; }
}

public interface ILogProcessor
{
    Task<IEnumerable<LogEntry>> ProcessAsync(string filePath);
}

public interface ILogAnalyzer
{
    Dictionary<string, int> CountByLevel(IEnumerable<LogEntry> logs);
    IEnumerable<LogEntry> FilterByLevel(IEnumerable<LogEntry> logs, string level);
}

public class TxtLogProcessor : ILogProcessor
{
    private readonly ILogger<TxtLogProcessor> _logger;

    public TxtLogProcessor(ILogger<TxtLogProcessor> logger)
    {
        _logger = logger;
    }

    public async Task<IEnumerable<LogEntry>> ProcessAsync(string filePath)
    {
        var lines = await File.ReadAllLinesAsync(filePath);
        var logs = new List<LogEntry>();

        foreach (var line in lines)
        {
            try
            {
                var parts = line.Split(' ', 3);
                if (parts.Length >= 3)
                {
                    logs.Add(new LogEntry
                    {
                        Timestamp = DateTime.Parse(parts[0]),
                        Level = parts[1],
                        Message = parts[2]
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"Falha ao processar linha: {line}. Erro: {ex.Message}");
            }
        }

        return logs;
    }
}

public class LogAnalyzer : ILogAnalyzer
{
    public Dictionary<string, int> CountByLevel(IEnumerable<LogEntry> logs)
    {
        return logs
            .GroupBy(l => l.Level)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public IEnumerable<LogEntry> FilterByLevel(IEnumerable<LogEntry> logs, string level)
    {
        return logs.Where(l => l.Level.Equals(level, StringComparison.OrdinalIgnoreCase));
    }
}

public class LogService
{
    private readonly ILogProcessor _processor;
    private readonly ILogAnalyzer _analyzer;
    private readonly ILogger<LogService> _logger;

    public LogService(ILogProcessor processor, ILogAnalyzer analyzer, ILogger<LogService> logger)
    {
        _processor = processor;
        _analyzer = analyzer;
        _logger = logger;
    }

    public async Task RunAnalysisAsync(string filePath)
    {
        _logger.LogInformation("Iniciando análise de logs...");
        var logs = await _processor.ProcessAsync(filePath);

        var counts = _analyzer.CountByLevel(logs);
        _logger.LogInformation("Contagem por nível:");
        foreach (var kvp in counts)
        {
            _logger.LogInformation($"{kvp.Key}: {kvp.Value}");
        }

        var errors = _analyzer.FilterByLevel(logs, "ERROR");
        _logger.LogInformation($"Total de erros encontrados: {errors.Count()}");
    }
}

class Program
{
    static async Task Main(string[] args)
    {
        var services = new ServiceCollection();

        services.AddLogging(builder => builder.AddConsole());
        services.AddSingleton<ILogProcessor, TxtLogProcessor>();
        services.AddSingleton<ILogAnalyzer, LogAnalyzer>();
        services.AddSingleton<LogService>();

        var provider = services.BuildServiceProvider();
        var logService = provider.GetRequiredService<LogService>();

        string sampleLogFile = "sample.log";
        await File.WriteAllLinesAsync(sampleLogFile, new[]
        {
            "2025-04-13T10:00:00 INFO Aplicação iniciada",
            "2025-04-13T10:05:00 ERROR Falha na conexão com banco",
            "2025-04-13T10:10:00 WARN Timeout detectado",
            "2025-04-13T10:12:00 ERROR NullReferenceException no módulo X"
        });

        await logService.RunAnalysisAsync(sampleLogFile);
    }
}