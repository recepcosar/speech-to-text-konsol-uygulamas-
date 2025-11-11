using System;
using System.Collections.Concurrent;
using System.Speech.Recognition;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SpeechToText;

internal static class Program
{
    private static readonly ManualResetEventSlim ShutdownSignal = new(false);
    private static int _shutdownRequested;
    private static SpeechRecognitionEngine? _recognizer;
    private static SendKeysDispatcher? _sendKeysDispatcher;

    [STAThread]
    private static void Main()
    {
        Console.Title = "Speech To Text";

        try
        {
            _sendKeysDispatcher = new SendKeysDispatcher();
            _recognizer = CreateRecognizer();
            _recognizer.SpeechRecognized += RecognizerOnSpeechRecognized;
            _recognizer.SpeechRecognitionRejected += RecognizerOnSpeechRecognitionRejected;
            _recognizer.RecognizeCompleted += RecognizerOnRecognizeCompleted;

            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                Shutdown();
            };

            Console.WriteLine("Dinleme başlatıldı. Çıkmak için Ctrl+C kısayolunu kullanın.");
            _recognizer.RecognizeAsync(RecognizeMode.Multiple);

            ShutdownSignal.Wait();
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine($"Tanıyıcı başlatılamadı: {ex.Message}");
        }
        catch (PlatformNotSupportedException ex)
        {
            Console.Error.WriteLine($"Platform desteklenmiyor: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Beklenmeyen hata: {ex.Message}");
        }
        finally
        {
            Shutdown();
        }
    }

    private static SpeechRecognitionEngine CreateRecognizer()
    {
        var engine = new SpeechRecognitionEngine();
        engine.SetInputToDefaultAudioDevice();
        engine.LoadGrammar(new DictationGrammar());
        engine.UpdateRecognizerSetting("CFGConfidenceRejectionThreshold", 60); // 0-100 arası
        return engine;
    }

    private static void RecognizerOnSpeechRecognized(object? sender, SpeechRecognizedEventArgs e)
    {
        if (e.Result == null || _sendKeysDispatcher == null)
        {
            return;
        }

        if (e.Result.Confidence < 0.60)
        {
            return;
        }

        var text = e.Result.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var formatted = EscapeForSendKeys(text) + " ";
        _sendKeysDispatcher.Enqueue(formatted);

        Console.WriteLine($"Tanınan: {text} (Güven: {e.Result.Confidence:P0})");
    }

    private static void RecognizerOnSpeechRecognitionRejected(object? sender, SpeechRecognitionRejectedEventArgs e)
    {
        Console.WriteLine("Konuşma anlaşılamadı.");
    }

    private static void RecognizerOnRecognizeCompleted(object? sender, RecognizeCompletedEventArgs e)
    {
        if (e.Error != null)
        {
            Console.Error.WriteLine($"Tanıma hatası: {e.Error.Message}");
        }
    }

    private static string EscapeForSendKeys(string text)
    {
        var builder = new StringBuilder(text.Length * 2);

        foreach (var ch in text)
        {
            switch (ch)
            {
                case '+':
                case '^':
                case '%':
                case '~':
                case '(':
                case ')':
                case '[':
                case ']':
                case '{':
                case '}':
                    builder.Append('{').Append(ch).Append('}');
                    break;
                case '\r':
                    break;
                case '\n':
                    builder.Append("{ENTER}");
                    break;
                case '\t':
                    builder.Append("{TAB}");
                    break;
                default:
                    builder.Append(ch);
                    break;
            }
        }

        return builder.ToString();
    }

    private static void Shutdown()
    {
        if (Interlocked.Exchange(ref _shutdownRequested, 1) == 1)
        {
            return;
        }

        try
        {
            _recognizer?.RecognizeAsyncCancel();
            _recognizer?.RecognizeAsyncStop();
        }
        catch
        {
            // yut
        }
        finally
        {
            _recognizer?.Dispose();
            _recognizer = null;
        }

        _sendKeysDispatcher?.Dispose();
        _sendKeysDispatcher = null;

        ShutdownSignal.Set();
    }
}

internal sealed class SendKeysDispatcher : IDisposable
{
    private readonly BlockingCollection<string> _queue = new();
    private readonly Thread _thread;

    public SendKeysDispatcher()
    {
        _thread = new Thread(RunMessageLoop)
        {
            IsBackground = true,
            Name = "SendKeysDispatcherThread"
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public void Enqueue(string payload)
    {
        if (!_queue.IsAddingCompleted)
        {
            _queue.Add(payload);
        }
    }

    private void RunMessageLoop()
    {
        using var timer = new System.Windows.Forms.Timer { Interval = 50 };
        timer.Tick += (_, _) =>
        {
            while (_queue.TryTake(out var payload))
            {
                try
                {
                    SendKeys.SendWait(payload);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Klavye girdisi gönderilemedi: {ex.Message}");
                }
            }

            if (_queue.IsAddingCompleted && _queue.Count == 0)
            {
                timer.Stop();
                Application.ExitThread();
            }
        };

        timer.Start();
        Application.Run();
    }

    public void Dispose()
    {
        _queue.CompleteAdding();
        if (!_thread.Join(TimeSpan.FromSeconds(2)))
        {
            _thread.Interrupt();
        }

        _queue.Dispose();
    }
}

