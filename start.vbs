Set fso = CreateObject("Scripting.FileSystemObject")
Set sh  = CreateObject("WScript.Shell")
rootDir = fso.GetParentFolderName(WScript.ScriptFullName)
exePath = rootDir & "\bin\StarPrismPet.exe"

If Not fso.FileExists(exePath) Then
    buildCmd = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File """ & rootDir & "\tools\install-plugin.ps1"""
    sh.Run buildCmd, 0, True
End If

sh.CurrentDirectory = rootDir
sh.Run """" & exePath & """", 0, False
