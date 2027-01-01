adt-ai-project-camera = Camera acceleration
adt-ai-project-camera-description = Reduces the cooldown between AI eye jumps by { $CameraCooldownReductionPercent }%.
adt-ai-project-medical = Diagnostics
adt-ai-project-medical-description = In the examine menu, select { health-examinable-verb-text } for creatures or { adt-ai-project-medical } for equipment. Shows damage, temperature and battery charge.
adt-ai-project-examine = Detailed examination
adt-ai-project-examine-description = Shows damage by type, blood level and bleeding rate in the health check.
adt-ai-project-compression = Memory compression
adt-ai-project-compression-description = Adds { $ram } TB of memory for { $cpu }% CPU.
adt-ai-project-memory-computing = In-memory computing
adt-ai-project-memory-computing-description = Uses { $ram } TB of memory to increase CPU speed by { $cpu }%.
adt-ai-project-memory-computing-upgrade = Faster memory access
adt-ai-project-memory-computing-upgrade-description = { adt-ai-project-memory-computing } uses { $ComputingSaving } TB less memory. Its CPU speed bonus increases by { $ComputingGainPercent } percentage points.
adt-ai-research-stop-compression = Stop { adt-ai-project-compression } first.
adt-ai-research-stop-computing = Stop { adt-ai-project-memory-computing } first.
adt-ai-project-firewall = Transfer protection
adt-ai-project-firewall-description = Doubles the time it takes to download the AI onto a card.
adt-ai-project-broadcast-cooldown = Emergency broadcast cooldown
adt-ai-project-broadcast-cooldown-description = Reduces the cooldown of holopad emergency broadcasts by { $HolopadBroadcastCooldownReductionPercent }%.
adt-ai-project-intercom = Intercom
adt-ai-project-intercom-description = Select an intercom to hear speech within { $Intercom } m. Reply on the { adt-ai-intercom-channel } channel.
adt-ai-project-intercom-range = Voice analysis
adt-ai-project-intercom-range-description = Extends reception by { $IntercomRange } m. Shows the speaker’s name and position relative to the intercom.
adt-ai-project-scan-blackouts = Power diagnostics
adt-ai-project-scan-blackouts-description = Shows unpowered devices, APC load, lowest battery charge and cable counts within { $ScanBlackouts } m.
adt-ai-project-compression-gain = Dense compression
adt-ai-project-compression-gain-description = Compression adds another { $CompressionGain } TB and reduces CPU use by { $CompressionSaving } percentage points.
adt-ai-project-broadcast-duration = Broadcast control protection
adt-ai-project-broadcast-duration-description = Extends broadcast control protection by { $BroadcastDuration } s. Shows the number of connected holopads.

ent-ADTActionAiIntercom = Connect to intercom
    .desc = Select a powered intercom in camera view. Select it again to disconnect.
ent-ADTActionAiPowerScan = Scan power grid
    .desc = Select an object in camera view to check nearby power.

adt-ai-telemetry-unavailable = The target is outside camera coverage on this grid.
adt-ai-intercom-started = Intercom connected.
adt-ai-intercom-stopped = Intercom disconnected.
adt-ai-intercom-failed = Select a working, powered intercom in camera view.
adt-ai-intercom-lost = Intercom connection lost.
adt-ai-intercom-channel = AI intercom
adt-ai-intercom-bearing = { $speaker } · ΔX { $x }, ΔY { $y }

adt-ai-scan-blackouts = Unpowered devices { $count }
adt-ai-scan-no-batteries = No batteries
adt-ai-scan-battery = Batteries { $count }, lowest charge { $value }%
adt-ai-scan-load = APCs supply { $supplied } W of { $load } W requested
adt-ai-scan-voltages = Cables HV { $hv }, MV { $mv }, LV { $lv }
adt-ai-project-motiontracking = Movement watch
adt-ai-project-motiontracking-description = Watch up to { $MotionTrackingLimit } targets. Report when they enter or leave camera coverage.
ent-ADTActionAiMotionTracking = { adt-ai-project-motiontracking }
    .desc = Select a target to start or stop tracking its movement.

adt-ai-project-threatrecognition = Weapon recognition
adt-ai-project-threatrecognition-description = Highlight people carrying weapons in their hands, on their back, belt or suit mount. Pockets and bags remain concealed.

adt-ai-project-coreoverdrive = Core overdrive
adt-ai-project-coreoverdrive-description = Increase CPU speed by { $OverdriveCpuBoostPercent }% for { $OverdriveDuration } seconds. Server cabinets produce more heat during overdrive.
ent-ADTActionAiCoreOverdrive = { adt-ai-project-coreoverdrive }
    .desc = Temporarily increase CPU speed. Server cabinets produce more heat during overdrive.

adt-ai-project-computebank = Compute reserve
adt-ai-project-computebank-description = Store up to { $capacity } THz·s of unused CPU work for research and ability charges.
ent-ADTActionAiComputeBank = { adt-ai-project-computebank }
    .desc = Spend stored computation on research or ability charges.

adt-ai-project-lawhistory = Law history
adt-ai-project-lawhistory-description = Keep the latest { $LawHistoryLimit } law changes with their time, previous text and replacement.
ent-ADTActionAiLawHistory = { adt-ai-project-lawhistory }
    .desc = Open the log of recent law changes.

adt-ai-project-cameraspeech = Camera speaker
adt-ai-project-cameraspeech-description = Speak through a selected camera. Click within 3 tiles of the camera to select it. Nearby speech is not relayed to the AI.
ent-ADTActionAiCameraSpeech = { adt-ai-project-cameraspeech }
    .desc = { adt-ai-project-cameraspeech-description }

adt-ai-project-dormancy = Emergency dormancy
adt-ai-project-dormancy-description = Stop programs and CPU jobs. Return to the core and reduce its backup battery drain to { $DormantIdleLoadPercent }% of the normal rate. Use again to wake up.
ent-ADTActionAiDormancy = { adt-ai-project-dormancy }
    .desc = Stop programs and CPU jobs to conserve backup battery power. Use again to wake up.

adt-ai-project-backupcore = Backup core
adt-ai-project-backupcore-description = Transfers the AI to an empty, intact, powered core on the same grid if its core fails or is destroyed.
