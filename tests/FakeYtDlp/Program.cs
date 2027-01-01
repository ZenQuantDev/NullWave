using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

var mode = Environment.GetEnvironmentVariable("FAKE_YTDLP_MODE") ?? "success";
var outDir = Environment.GetEnvironmentVariable("FAKE_YTDLP_OUTDIR") ?? Path.GetTempPath();
var argsFile = Environment.GetEnvironmentVariable("FAKE_YTDLP_ARGSFILE");

if (argsFile != null) File.WriteAllLines(argsFile, args);

if (args is ["--version"]) { Console.WriteLine("2026.12.01"); return; } // so the app itself can run with this downloader

switch (mode)
{
    case "success":
        Console.Error.WriteLine("[download] Destination: fake audio");
        Console.WriteLine("[download] 100% of 10.00MiB");
        var fakeFile = Path.Combine(outDir, "fake_track [abc123].mp3");
        File.WriteAllText(fakeFile, "fake audio data");
        Console.WriteLine(fakeFile);
        break;
    case "lookup": // one song; every question is written down. "FAST" in the link: the quick way fails
        File.AppendAllText(Path.Combine(outDir, "asked.log"), (Array.IndexOf(args, "--extractor-args") >= 0 ? "quick " : "full ") + args[^1] + "\n");
        if (args[^1].Contains("FAST") && Array.IndexOf(args, "--extractor-args") >= 0 || args[^1].Contains("GONE")) { Console.Error.WriteLine("ERROR: not available"); Environment.Exit(1); }
        Console.WriteLine($"A Song\nAn Artist\n{(args[^1].Contains("NOCOVER") ? "http://127.0.0.1:9/cover.jpg" : "NA")}\n{(args[^1].Contains("NOLENGTH") ? "NA" : "213")}");
        break;
    case "playlist": // the list itself, then a normal download for each track
        if (Array.IndexOf(args, "--flat-playlist") >= 0)
        {
            Console.WriteLine("{\"id\":\"abcdefghijk\",\"title\":\"Listed Song\",\"artist\":\"Artist\"}");
            break;
        }
        var listed = Path.Combine(outDir, "listed_track.mp3");
        File.WriteAllText(listed, "fake audio data");
        Console.WriteLine(listed);
        break;
    case "soundcloud_set_hangs":
    case "soundcloud_set": // SoundCloud lists some songs of a set as a bare link; their names come from a second question
        if (Array.IndexOf(args, "--flat-playlist") >= 0) { var id = args[^1].EndsWith("other-set") ? "47127632" : "47127631"; Console.WriteLine($"{{\"id\":\"{id}\",\"url\":\"https://api-v2.soundcloud.com/tracks/{id}\"}}"); break; }
        if (mode == "soundcloud_set_hangs") goto case "hang";
        if (Array.IndexOf(args, "--no-download") >= 0) { Console.WriteLine("Real Name\nReal Artist\nNA\n60"); break; }
        goto case "success";
    case "playlist_second_hangs": // two songs: the first arrives, the second stays half-written
        if (Array.IndexOf(args, "--flat-playlist") >= 0)
        {
            Console.WriteLine("{\"id\":\"aaaaaaaaaaa\",\"title\":\"First\",\"artist\":\"Artist\"}");
            Console.WriteLine("{\"id\":\"bbbbbbbbbbb\",\"title\":\"Second\",\"artist\":\"Artist\"}");
            break;
        }
        if (args[^1].Contains("bbbbbbbbbbb")) goto case "partial";
        goto case "success";
    case "playlist_file": // the list comes from a file the test changes; a song whose id is in FAKE_YTDLP_BROKEN fails, one in FAKE_YTDLP_SLOW never ends
        var question = Array.IndexOf(args, "--flat-playlist") >= 0;
        File.AppendAllText(Path.Combine(outDir, "asked.log"), (question ? "list" : args[^1]) + "\n");
        if (question)
        {
            var text = File.ReadAllText(Path.Combine(outDir, "list.txt"));
            if (!text.StartsWith("ERROR")) { Console.Write(text); break; }
            Console.Error.WriteLine(text);
            Environment.Exit(1);
        }
        var song = args[^1][(args[^1].IndexOf("v=") + 2)..];
        if ((Environment.GetEnvironmentVariable("FAKE_YTDLP_BROKEN") ?? "").Contains(song)) goto case "error";
        if ((Environment.GetEnvironmentVariable("FAKE_YTDLP_SLOW") ?? "").Contains(song)) goto case "hang";
        var songFile = Path.Combine(outDir, song + ".mp3");
        File.WriteAllText(songFile, "fake audio data");
        Console.WriteLine(songFile);
        break;
    case "error":
        Console.Error.WriteLine("ERROR: Video unavailable");
        Environment.Exit(1);
        break;
    case "hang":
        Console.Error.WriteLine("Hanging forever...");
        Thread.Sleep(Timeout.Infinite);
        break;
    case "partial": // leaves a half-written file, then never ends
        var template = args[Array.IndexOf(args, "--output") + 1];
        var part = template.Replace("%(title).180B", "Half").Replace("%(id).30B", "vid12345678").Replace("%(ext)s", "webm.part");
        File.WriteAllText(part, "half");
        Console.WriteLine("[download] 50.0% of 10.00MiB");
        Thread.Sleep(Timeout.Infinite);
        break;
    case "no_output_once": // succeeds without a file the first time
        var marker = Path.Combine(outDir, "first_run");
        if (!File.Exists(marker)) { File.WriteAllText(marker, ""); break; }
        var late = Path.Combine(outDir, "late_track.mp3");
        File.WriteAllText(late, "fake audio data");
        Console.WriteLine(late);
        break;
    case "no_output":
        Environment.Exit(0);
        break;
    case "duplicate":
        Console.WriteLine("Already downloaded");
        Environment.Exit(0);
        break;
    case "metadata":
        Console.WriteLine("Fake Title");
        Console.WriteLine("Fake Artist");
        Console.WriteLine("NA");
        Console.WriteLine("245.5");
        break;
    case "metadata_na":
        for (var i = 0; i < 4; i++) Console.WriteLine("NA");
        break;
}