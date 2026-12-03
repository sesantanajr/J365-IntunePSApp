$group = Get-LocalGroup -SID 'S-1-5-32-544' -ErrorAction SilentlyContinue
$members = @(Get-LocalGroupMember -Group $group -ErrorAction SilentlyContinue | ForEach-Object { $_.Name })
if ($members.Count -gt 4) { Write-Output ("High local admin count ($($members.Count)): " + ($members -join ', ')); exit 1 }
Write-Output ('Local admins: ' + ($members -join ', '))
exit 0
