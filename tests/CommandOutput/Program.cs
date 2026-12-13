// Loader-reply classifier regression tests (no hardware, no processes).
//
// Every fixture below is a shape that real `fastboot` prints, not an invented string:
//   * success/failure lines: fastboot-src/src/engine.c:126 (cb_default) writes
//     `OKAY [%7.3fs]` and `FAILED (%s)` to *stderr*, and AOSP fastboot prints the action
//     prefix in front of it (`Erasing 'frp'  ...  OKAY [  0.005s]`).
//   * `IGNORE, product is ...` and the multi-line FAILED/Device/Update block: engine.c:246,270.
//   * `fastboot: error: Command failed`: the AOSP error line seen when the device is absent.
//
// The rules under test: failure wins across both streams, a success token is line-FINAL and is
// accepted on either stream, and anything else stays Unknown (never a success).
using Kirin_Tool.Services.Verdict;

int checks = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL " + name); Console.WriteLine("PASS " + name); checks++; }
void Expect(string? stdout, string? stderr, CommandOutputVerdict expected, string name)
{
    var actual = CommandOutput.Classify(stdout, stderr);
    if (actual != expected) throw new Exception($"FAIL {name}: Classify(stdout='{stdout}', stderr='{stderr}') = {actual}, expected {expected}");
    Console.WriteLine("PASS " + name);
    checks++;
}

// ---- success shapes -------------------------------------------------------------------------
Expect("OKAY [  0.005s]", null, CommandOutputVerdict.Succeeded,
    "line-leading OKAY on stdout succeeds");
Expect(null, "OKAY [  0.005s]", CommandOutputVerdict.Succeeded,
    "OKAY on stderr succeeds (engine.c:126 writes it there)");
Expect(null, "Writing 'oeminfo'                              OKAY [  0.020s]", CommandOutputVerdict.Succeeded,
    "flash reply with the action prefix and a line-final OKAY succeeds");
Expect("Erasing 'frp'                                      OKAY [  0.005s]", null, CommandOutputVerdict.Succeeded,
    "erase reply with the action prefix succeeds (StartsWith(\"OKAY\") used to miss it)");
Expect(null, "Sending 'boot' (1024 KB)                          OKAY [  0.100s]", CommandOutputVerdict.Succeeded,
    "sending reply succeeds");
Expect(null, "Rebooting                                          OKAY [  0.004s]", CommandOutputVerdict.Succeeded,
    "reboot reply succeeds");
Expect(null, "SUCCESS", CommandOutputVerdict.Succeeded,
    "the SUCCESS token is accepted too");
Expect(null, "UltraFlash refused (remote: 'Command not allowed'); using standard flashing\nSending 'oeminfo' (65536 KB)    OKAY [  1.500s]\nWriting 'oeminfo'    OKAY [  0.500s]\nFinished. Total time: 2.010s",
    CommandOutputVerdict.Succeeded,
    "benign UltraFlash fallback notice followed by standard flash OKAY succeeds");

// ---- failure wins ---------------------------------------------------------------------------
Expect(null, "FAILED (remote: 'Command not allowed')", CommandOutputVerdict.Failed,
    "failure token on stderr fails");
Expect("Erasing 'frp'   OKAY [  0.005s]", "FAILED (remote: 'erase not allowed')", CommandOutputVerdict.Failed,
    "failure wins over an earlier OKAY");
Expect("OKAY [  0.005s]\nFAILED (remote: 'not support')", null, CommandOutputVerdict.Failed,
    "a trailing FAILED on the same stream still fails (the old Contains(\"OKAY\") false success)");
Expect(null, "FAILED\n\nDevice boot is 'locked'.\nUpdate requires 'unlocked'.\n",
    CommandOutputVerdict.Failed, "the multi-line cb_check failure block fails");
Expect(null, "fastboot: error: Command failed", CommandOutputVerdict.Failed,
    "the standard fastboot client error line fails");
Expect(null, "Cannot open device", CommandOutputVerdict.Failed,
    "a 'Cannot ...' line fails");
Expect("(bootloader) dump: not support", null, CommandOutputVerdict.Failed,
    "a loader 'not support' answer fails");

// ---- Unknown is the default, never a success ------------------------------------------------
Expect(null, "< waiting for any device >", CommandOutputVerdict.Unknown,
    "preamble on stderr is not a verdict");
Expect(null, "IGNORE, product is kirin990 required only for boot [  0.010s]", CommandOutputVerdict.Unknown,
    "an IGNORE line that ends in a timing is not a success (engine.c:246)");
Expect("OKAYISH is not a token", null, CommandOutputVerdict.Unknown,
    "a longer word that merely starts with OKAY is not a success");
Expect("(bootloader) product: ELS-AN00", null, CommandOutputVerdict.Unknown,
    "a loader variable read is not a success on its own");
Expect("Finished. Total time: 0.006s", null, CommandOutputVerdict.Unknown,
    "the trailing timing line alone is not a success");
Expect("", "", CommandOutputVerdict.Unknown, "empty output is Unknown");
Expect(null, null, CommandOutputVerdict.Unknown, "missing output is Unknown");

// ---- the merged-stream legacy entry point keeps the same rules -------------------------------
Check(CommandOutput.Classify("Erasing 'frp'   OKAY [  0.005s]") == CommandOutputVerdict.Succeeded,
    "merged-stream Classify accepts a line-final OKAY");
Check(CommandOutput.Classify("OKAY [  0.001s]\nFAILED (remote: 'x')") == CommandOutputVerdict.Failed,
    "merged-stream Classify still lets failure win");

Console.WriteLine($"PASS {checks} command-output checks passed; no device, fastboot binary or process was used.");
return 0;
