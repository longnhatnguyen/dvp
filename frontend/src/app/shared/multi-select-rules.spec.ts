import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  MsGroup, groupState, parseSelection, sameSelection, selectionLabel, serializeSelection, toggleGroup, toggleOption,
} from './multi-select-rules';

const G: MsGroup[] = [
  { label: 'Đăng nhập', options: [{ value: 'login.success', label: 'Đăng nhập thành công' }, { value: 'login.failure', label: 'Đăng nhập thất bại' }, { value: 'logout', label: 'Đăng xuất' }] },
  { label: 'Vai trò', options: [{ value: 'role.create', label: 'Tạo vai trò' }, { value: 'role.delete', label: 'Xoá vai trò' }] },
];
const set = (...v: string[]) => new Set(v);

test('URL cũ dạng tiền tố (action=login) bung thành các mục con', () => {
  assert.deepEqual([...parseSelection('login', G)], ['login.success', 'login.failure']);
  assert.deepEqual([...parseSelection('role,logout', G)].sort(), ['logout', 'role.create', 'role.delete']);
});

test('mã đúng giữ nguyên; "logout" không bị coi là tiền tố của "login"', () => {
  assert.deepEqual([...parseSelection('logout', G)], ['logout']);
  assert.deepEqual([...parseSelection(' login.failure , ,role.delete', G)], ['login.failure', 'role.delete']);
});

test('mục lạ giữ nguyên, không âm thầm mất lọc', () => {
  assert.deepEqual([...parseSelection('sync.tos', G)], ['sync.tos']);
  assert.equal(serializeSelection(set('sync.tos', 'logout'), G), 'logout,sync.tos');
});

test('ghi theo thứ tự cây; chọn đủ mọi mục thì rỗng (không lọc)', () => {
  assert.equal(serializeSelection(set('role.delete', 'login.success'), G), 'login.success,role.delete');
  assert.equal(serializeSelection(set('login.success', 'login.failure', 'logout', 'role.create', 'role.delete'), G), '');
  assert.equal(serializeSelection(set(), G), '');
});

test('ô cha 3 trạng thái và bấm ô cha', () => {
  assert.equal(groupState(G[0], set()), 'none');
  assert.equal(groupState(G[0], set('logout')), 'some');
  assert.equal(groupState(G[0], set('login.success', 'login.failure', 'logout')), 'all');
  // Một phần → chọn cả nhóm; đủ → bỏ cả nhóm; nhóm khác không đổi.
  assert.deepEqual([...toggleGroup(G[0], set('logout', 'role.create'))].sort(), ['login.failure', 'login.success', 'logout', 'role.create']);
  assert.deepEqual([...toggleGroup(G[0], set('login.success', 'login.failure', 'logout', 'role.create'))], ['role.create']);
});

test('bấm mục con bật/tắt', () => {
  assert.deepEqual([...toggleOption('logout', set())], ['logout']);
  assert.deepEqual([...toggleOption('logout', set('logout'))], []);
});

test('chữ trên ô', () => {
  assert.equal(selectionLabel(set(), G, 'Mọi hành động', 'hành động'), 'Mọi hành động');
  assert.equal(selectionLabel(set('logout'), G, 'Mọi hành động', 'hành động'), 'Đăng xuất');
  assert.equal(selectionLabel(set('logout', 'role.create'), G, 'Mọi hành động', 'hành động'), '2 hành động');
  assert.equal(selectionLabel(set('login.success', 'login.failure', 'logout', 'role.create', 'role.delete'), G, 'Mọi hành động', 'hành động'), 'Mọi hành động');
});

test('so sánh hai lựa chọn không theo thứ tự', () => {
  assert.equal(sameSelection(set('a', 'b'), set('b', 'a')), true);
  assert.equal(sameSelection(set('a'), set('a', 'b')), false);
});
