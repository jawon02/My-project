# P3: 슬라임 몸 안의 의미 없는 글자 제거 (OpenCV inpaint). x 핵·눈·몸체는 건드리지 않음
import cv2, numpy as np
src = cv2.imread('art/Enemy_Slime.png', cv2.IMREAD_UNCHANGED)   # BGRA
bgr, a = src[:,:,:3].copy(), src[:,:,3]
boxes = {  # (x0,y0,x1,y1) 원본 좌표
 'L':(98,240,130,283), 'gamma':(138,276,180,320), 'T':(315,245,360,295),
 'epsilon':(292,337,317,360), 'o':(332,333,357,358), 'top_v':(205,185,224,200), 'right_faint':(370,262,404,300)}
mask = np.zeros(a.shape, np.uint8)
hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV)
lum = cv2.cvtColor(bgr, cv2.COLOR_BGR2GRAY).astype(int)
for k,(x0,y0,x1,y1) in boxes.items():
    sub = lum[y0:y1, x0:x1]
    # 상자 테두리 밝기 = 주변 몸체 밝기. 그보다 확실히 밝은 픽셀 = 글자
    border = np.concatenate([sub[0],sub[-1],sub[:,0],sub[:,-1]])
    thr = np.percentile(border, 70) + 14
    m = (sub > thr).astype(np.uint8)*255
    mask[y0:y1, x0:x1] = np.maximum(mask[y0:y1, x0:x1], m)
mask = cv2.dilate(mask, np.ones((3,3),np.uint8), iterations=2)
mask[a < 250] = 0                       # 투명·가장자리 픽셀은 건드리지 않음
out = cv2.inpaint(bgr, mask, 6, cv2.INPAINT_TELEA)
res = np.dstack([out, a])
cv2.imwrite('art/Enemy_Slime_cleaned.png', res)
cv2.imwrite('/tmp/slime_mask.png', mask)
print('masked px', int((mask>0).sum()))
