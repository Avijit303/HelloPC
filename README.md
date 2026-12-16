![Hello PC for Windows. The voice orb moves through listening, thinking and speaking.](assets/hello-pc.gif)

<p align="center">
  <a href="#run-on-windows"><strong>Get started</strong></a> &nbsp; · &nbsp;
  <a href="#local-ai-conversation">Talk to the assistant</a> &nbsp; · &nbsp;
  <a href="#customize">Customize commands</a> &nbsp; · &nbsp;
  <a href="#build-from-source">Build from source</a>
</p>

**“Hello PC, start coding.”** Open GitHub, File Explorer and Notepad with one phrase.

**“Hello PC, ask assistant.”** Wait for the listening prompt, then ask a question. With Ollama running locally, you can hear the answer and ask a follow-up without repeating the wake phrase.

## Run on Windows

1. Extract the Windows ZIP to a permanent folder. Keep HelloPC.exe and commands.txt together.
2. Close any older Hello PC instance, then run HelloPC.exe. The microphone starts automatically.
3. Say **Hello PC open calculator**. Select a phrase to preview its action, or double-click to run without speaking.
4. Use **Hide to tray** to leave the microphone active. Double-click the tray icon to restore. Say **Hello PC stop listening** to release the microphone. Click **Start listening** to resume.

Requires 64-bit Windows with .NET Framework 4.8, an English default desktop speech recognizer and a working default microphone. Tested with simulated speech on Windows 10 using English (UK). Available app shortcuts vary by machine. This app runs during a signed-in session and cannot power on or unlock a PC.

Tagged GitHub releases include a test-signed MSIX alongside the Windows ZIP. To install it, import the matching `HelloPC-test.cer` into **Current User > Trusted People** before opening the MSIX. Only trust certificates from a release you have verified; this test certificate is not a production publisher certificate.

## Customize

Click **Edit commands**, save in Notepad, then click **Reload**. The first launch copies the bundled defaults into %APPDATA%\HelloPC\commands.txt. Changes go in that personal copy. Back it up and rename it while the app is closed to restore defaults.

~~~text
wake | hey computer
confidence | 0.78
site | open issues | https://github.com/issues
routine | review issues | open issues, open notepad
# app | open editor | C:\Tools\Editor.exe
~~~

Use one wake phrase and one confidence value from 0.50 to 1.00. Higher values reduce accidental activations but can reject valid speech. Use unique English phrases with letters, numbers and single spaces. App paths must point to existing executables on a drive, without arguments. Routines run up to six previously defined single actions in order. They do not wait for each window to load. An error stops later actions. Nested routines are disabled.

Built-ins include open files, open downloads, open documents, open calculator, open settings, open paint, volume up, volume down, toggle mute, play or pause, next track and show commands. Common browser and Office shortcuts are discovered from the Start menu. Search the list for exact phrases.

## Privacy and control

Recognition uses the Windows desktop speech engine. The app does not save audio or send it to a cloud service. Opening sites and other apps can connect to the internet. Nearby speech and recordings may trigger commands. Only add trusted executables and URLs. Review shared profiles before using them.

Start at sign-in is optional and uses the current user's Windows Run entry named HelloPC. Uncheck it before moving or removing the program. It shares this entry with the original Hello PC app.

## Build from source

Run in Windows PowerShell from the repository root. No NuGet restore is required.

~~~powershell
.\build.ps1
.\bin\Tests.exe --test speech
~~~

The build uses the 64-bit .NET Framework compiler, tests phrase matching, routine ordering and configuration validation, and produces bin\HelloPC-Windows.zip. The optional second command simulates recognition with the installed Windows engine without launching actions. GitHub Actions builds and uploads a Windows artifact on pushes and pull requests. Hosted builds skip speech simulation.

## Troubleshooting

If listening fails, check **Microphone privacy** for desktop app access and **Sound settings** for the default input device. Check the default language in Windows Speech Recognition. If a phrase is missing, check the Start menu shortcut or add an app entry. To test reload, add an invalid line while listening and confirm the previous list remains available. Fix the line, save and reload.

## Local AI conversation

Run Ollama locally with qwen2.5:1.5b installed. The voice launcher works independently if Ollama is unavailable. On a new machine with Ollama installed, run `ollama pull qwen2.5:1.5b` once.

1. Say **Hello PC ask assistant**. Pause until the dialog displays Listening.
2. Ask **Why is the sky blue?** Wait for the spoken answer.
3. When Listening returns, say **Explain that more simply**. No wake phrase is needed in the dialog.
4. Say **Back to commands** while listening, click that button or press Escape. If listening times out, click Speak to try again.

Click **Ask AI** for typed chat. The voice trigger enables **Listen after reply** by default. Turn it off to speak one question at a time. Clear memory removes the last four exchanges kept in RAM between chats. Closing the app also clears them. Only text goes to the local Ollama endpoint at 127.0.0.1:11434. The assistant has no browsing or command execution tools. Check important answers independently.

For an optional integration test, run `.\bin\Tests.exe --test ai` after building. This prints two local answers to check follow-up context.
