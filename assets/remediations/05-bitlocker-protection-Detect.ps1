$vol = Get-BitLockerVolume -MountPoint 'C:' -ErrorAction SilentlyContinue
if (-not $vol) { Write-Output 'BitLocker cmdlets unavailable.'; exit 0 }
if ($vol.VolumeStatus -eq 'FullyEncrypted' -and $vol.ProtectionStatus -eq 'Off') {
    Write-Output 'BitLocker protection is suspended on C:.'
    exit 1
}
Write-Output "BitLocker status: $($vol.VolumeStatus) / Protection=$($vol.ProtectionStatus)"
exit 0
