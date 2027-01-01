using System.Collections.Generic;

namespace Mesen.Utilities;

// Pure state machine: one complete press/release creates at most one binding.
// An initial release interval also prevents a held gamepad button opening the
// window from being assigned to the first direction.
public sealed class BatchCaptureGate
{
	private const long ReleaseDelayMs = 100;
	private bool _armed;
	private ushort _pending;
	private long _releasedSince = -1;

	public void Reset()
	{
		_armed = false;
		_pending = 0;
		_releasedSince = -1;
	}

	public ushort Poll(IReadOnlyList<ushort> keys, long nowMs)
	{
		if(keys.Count == 0) {
			if(_releasedSince < 0) _releasedSince = nowMs;
			if(nowMs - _releasedSince >= ReleaseDelayMs) {
				if(_pending != 0) {
					ushort captured = _pending;
					Reset();
					_releasedSince = nowMs;
					return captured;
				}
				_armed = true;
			}
		} else {
			_releasedSince = -1;
			if(_armed) {
				_armed = false;
				_pending = keys.Count == 1 ? keys[0] : (ushort)0;
			}
		}
		return 0;
	}
}
