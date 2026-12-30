import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { envelopeInterceptor } from '../http/envelope.interceptor';
import { MediaApi } from './media.api';
import { TaskAttachment, User } from './models';

describe('MediaApi with envelopeInterceptor', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([envelopeInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    return {
      api: TestBed.inject(MediaApi),
      http: TestBed.inject(HttpTestingController),
    };
  }

  it('unwraps listTaskAttachments once into an array', () => {
    const { api, http } = setup();
    const expected: TaskAttachment[] = [
      {
        id: 'att-1',
        taskId: 'task-1',
        fileName: 'spec.pdf',
        mimeType: 'application/pdf',
        isImage: false,
        uploadedSizeBytes: 1024,
        compressedSizeBytes: 1024,
        width: null,
        height: null,
        processingStatus: 'Ready',
        failureReason: null,
        uploadedById: 'user-1',
        uploadedByName: 'Islam',
        createdAt: '2026-12-30T00:00:00Z',
      },
    ];

    let actual: TaskAttachment[] | undefined;
    api.listTaskAttachments('team-1', 'task-1').subscribe((res) => (actual = res));

    const req = http.expectOne('/api/teams/team-1/tasks/task-1/attachments');
    req.flush({ isSuccess: true, data: expected });

    expect(actual).toEqual(expected);
    http.verify();
  });

  it('unwraps uploadTaskAttachment once into the created attachment', () => {
    const { api, http } = setup();
    const expected: TaskAttachment = {
      id: 'att-2',
      taskId: 'task-1',
      fileName: 'photo.png',
      mimeType: 'image/png',
      isImage: true,
      uploadedSizeBytes: 2048,
      compressedSizeBytes: null,
      width: null,
      height: null,
      processingStatus: 'Pending',
      failureReason: null,
      uploadedById: 'user-1',
      uploadedByName: 'Islam',
      createdAt: '2026-12-30T00:00:00Z',
    };

    let actual: TaskAttachment | undefined;
    const file = new File(['png'], 'photo.png', { type: 'image/png' });
    api.uploadTaskAttachment('team-1', 'task-1', file).subscribe((res) => (actual = res));

    const req = http.expectOne('/api/teams/team-1/tasks/task-1/attachments');
    expect(req.request.method).toBe('POST');
    req.flush({ isSuccess: true, data: expected });

    expect(actual).toEqual(expected);
    http.verify();
  });

  it('unwraps uploadAvatar once into the updated user', () => {
    const { api, http } = setup();
    const expected: User = {
      id: 'user-1',
      firstName: 'Islam',
      lastName: 'Elbadawy',
      fullName: 'Islam Elbadawy',
      email: 'islam@taskflow.dev',
      isActive: true,
      createdAt: '2026-12-30T00:00:00Z',
      hasPassword: true,
      isSuperAdmin: true,
      avatarUrl: '/api/media/avatars/av-1',
    };

    let actual: User | undefined;
    const file = new File(['png'], 'me.png', { type: 'image/png' });
    api.uploadAvatar(file).subscribe((res) => (actual = res));

    const req = http.expectOne('/api/users/me/avatar');
    expect(req.request.method).toBe('PUT');
    req.flush({ isSuccess: true, data: expected });

    expect(actual).toEqual(expected);
    http.verify();
  });
});
