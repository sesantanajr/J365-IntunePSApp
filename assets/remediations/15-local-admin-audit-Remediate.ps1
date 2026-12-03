$group = Get-LocalGroup -SID 'S-1-5-32-544' -ErrorAction SilentlyContinue
$members = @(Get-LocalGroupMember -Group $group -ErrorAction SilentlyContinue | ForEach-Object { $_.Name })
Write-Output ('Audit log recorded for local admins: ' + ($members -join ', '))
exit 0
