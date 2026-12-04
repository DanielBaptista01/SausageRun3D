from pathlib import Path
import re, json, zipfile, hashlib, sys
root=Path('/mnt/data/SausageRun3D_HUD_V29_3_Avisos_Pronto')
files = {
 'hang':root/'Assets/_SausageRun3D/GameFixV29/HangHUDV291/Runtime/SRHangHintV291.cs',
 'glow':root/'Assets/_SausageRun3D/GameFixV29/HangHUDV293/Runtime/SRGrabPromptReadyFxV293.cs',
 'editor':root/'Assets/_SausageRun3D/GameFixV29/HangHUDV293/Editor/SRHangReadyInstallerV293.cs',
}
assert all(p.is_file() for p in files.values())

def check_balance(source):
    # Remove ordinary C# strings, chars, multiline and line comments.
    pattern = r'//[^\n]*|/\*[\s\S]*?\*/|@"(?:[^"]|"")*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\''
    cleaned = re.sub(pattern, lambda m:' ' * len(m.group(0)), source)
    stack=[]
    for i,ch in enumerate(cleaned):
        if ch in '([{': stack.append((ch,i))
        elif ch in ')]}':
            assert stack and {'(':')','[':']','{':'}'}[stack[-1][0]] == ch, (i,ch,stack[-5:])
            stack.pop()
    assert not stack, stack[-5:]
for label, p in files.items():
    s=p.read_text(encoding='utf-8-sig')
    check_balance(s)
    assert '#error' not in s
    assert 'GetInstanceID(' not in s
    assert 'Input.GetKeyDown' not in s
    print(f'PASS  {label:8}  {p.stat().st_size} bytes  braces/quotes/directives inspected')
hang=files['hang'].read_text()
glow=files['glow'].read_text()
editor=files['editor'].read_text()
checks=[
 ('4 command labels', 'new Text[4]' in hang and 'for (int i = 0; i < 4; i++)' in hang),
 ('space command', 'jumpKeys = "ESPAÇO"' in hang and 'Pular para outra borda' in hang),
 ('space+Q preprompt', '"ESPAÇO + Q"' in hang and 'CanOfferHangNow()' in hang),
 ('real hang flag', 'ReportHangAvailability' in hang and 'requireActualCanHang = true' in hang),
 ('hang glow when eligible only', 'visible && pulseReadyHangPrompt' in hang and 'preHangGroup.alpha' in hang),
 ('grab checked 3d', 'SRPromptRangeV292.CanOffer(' in glow),
 ('grab legacy guarded fallback', 'allowLegacyPromptFallback' in glow and 'SRPromptRangeV292.CanOfferAny' in glow),
 ('grab UI must be visible', 'promptGroup.alpha < .02f' in glow),
 ('restoration on disable', 'ResetVisual();' in glow),
 ('backups and undo', 'BackupScene(scene)' in editor and 'Undo.AddComponent' in editor),
 ('editor-only installer', editor.strip().startswith('#if UNITY_EDITOR') and editor.strip().endswith('#endif')),
 ('no gameplay input changes', all('KeyCode.' not in s and 'Keyboard.current' not in s for s in [hang,glow])),
]
for msg, condition in checks:
    print(('PASS' if condition else 'FAIL'),msg)
assert all(ok for _, ok in checks)
print('ALL STATIC CHECKS PASSED')
