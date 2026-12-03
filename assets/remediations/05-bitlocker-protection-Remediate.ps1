Resume-BitLocker -MountPoint 'C:' -ErrorAction Stop | Out-Null
Write-Output 'BitLocker protection resumed on C:.'
exit 0
