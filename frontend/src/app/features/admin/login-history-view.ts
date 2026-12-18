import { IconName } from '../../shared/icon';
import { LoginResult } from './admin.models';

/** Đăng nhập sai và tạm khoá có icon kèm chữ, tô màu như màn Nhật ký; thành công và đăng xuất để trơn. */
export const RESULT_TONE: Record<LoginResult, 'warning' | 'critical' | 'none'> = {
  success: 'none',
  failure: 'warning',
  locked: 'critical',
  logout: 'none',
};

export const RESULT_ICON: Partial<Record<LoginResult, IconName>> = { failure: 'warning', locked: 'lock' };
